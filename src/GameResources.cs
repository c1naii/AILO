using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

namespace Ailo
{
    internal sealed partial class Browser
    {
        private readonly Timer resourceTimer = new Timer { Interval = 2000 };
        private readonly Stopwatch resourceClock = Stopwatch.StartNew();
        private readonly Dictionary<int, double> previousCpu = new Dictionary<int, double>();
        private long previousSample;
        private bool sampling, watchingResources;
        private SafeFileHandle cpuJob;
        private int appliedCpu, suspendedTabs;

        [StructLayout(LayoutKind.Sequential)]
        private struct CpuRate
        {
            public uint Flags, Rate;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateJobObject(IntPtr attributes, string name);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AssignProcessToJobObject(SafeFileHandle job, IntPtr process);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetInformationJobObject(SafeFileHandle job, int infoClass, ref CpuRate data, int length);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool IsProcessInJob(IntPtr process, SafeFileHandle job, out bool member);

        private void InitializeResourceControls()
        {
            var job = CreateJobObject(IntPtr.Zero, null);
            using (var app = Process.GetCurrentProcess())
            {
                if (!job.IsInvalid && AssignProcessToJobObject(job, app.Handle)) cpuJob = job;
                else job.Dispose();
            }
            resourceTimer.Tick += ReadResources;
            FormClosed += (s, e) => {
                resourceTimer.Dispose();
                if (cpuJob != null) cpuJob.Dispose();
            };
        }

        private int MemoryBudget
        {
            get {
                return preferences != null && preferences.game && preferences.ramLimit >= 256
                    ? Math.Min(32768, preferences.ramLimit) : 0;
            }
        }

        private void UpdateResourceControls()
        {
            if (preferences == null) return;
            int limit = preferences.game && preferences.cpuLimit > 0
                ? Math.Max(5, Math.Min(100, preferences.cpuLimit)) : 0;
            if (cpuJob != null && appliedCpu != limit)
            {
                var rate = new CpuRate { Flags = limit > 0 ? 5u : 0u, Rate = (uint)(limit * 100) };
                if (SetInformationJobObject(cpuJob, 15, ref rate, Marshal.SizeOf(typeof(CpuRate)))) appliedCpu = limit;
            }
            if (MemoryBudget > 0) ReleaseSpareView();
            if (watchingResources || MemoryBudget > 0)
            {
                resourceTimer.Start();
                ReadResources(null, EventArgs.Empty);
            }
            else
            {
                resourceTimer.Stop();
                previousCpu.Clear();
            }
        }

        private sealed class ProcessSample
        {
            public int Id;
            public double Cpu;
            public long PrivateBytes;
            public bool InJob;
        }

        private ProcessSample SampleProcess(int id)
        {
            try
            {
                using (var p = Process.GetProcessById(id))
                {
                    bool member = false;
                    if (appliedCpu > 0 && cpuJob != null && !cpuJob.IsClosed)
                        IsProcessInJob(p.Handle, cpuJob, out member);
                    return new ProcessSample { Id = id, Cpu = p.TotalProcessorTime.TotalMilliseconds,
                        PrivateBytes = p.PrivateMemorySize64, InJob = member };
                }
            }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
            catch (System.ComponentModel.Win32Exception) { return null; }
        }

        private async void ReadResources(object sender, EventArgs args)
        {
            if (sampling || shell.CoreWebView2 == null || Disposing || IsDisposed) return;
            sampling = true;
            try
            {
                int id;
                using (var app = Process.GetCurrentProcess()) id = app.Id;
                var ids = shell.CoreWebView2.Environment.GetProcessInfos().Select(p => p.ProcessId);
                if (environment != null) ids = ids.Concat(environment.GetProcessInfos().Select(p => p.ProcessId));
                var processIds = ids.Concat(new[] { id }).Distinct().ToArray();
                var samples = await Task.Run(() => processIds.Select(SampleProcess).Where(p => p != null).ToArray());
                if (Disposing || IsDisposed || (!watchingResources && MemoryBudget == 0)) return;
                long now = resourceClock.ElapsedMilliseconds;
                double used = 0;
                foreach (var p in samples)
                {
                    double prior;
                    if (previousCpu.TryGetValue(p.Id, out prior)) used += Math.Max(0, p.Cpu - prior);
                }
                double? cpu = previousCpu.Count == 0 ? (double?)null
                    : Math.Min(100, Math.Round(100 * used / (Math.Max(1, now - previousSample) * Environment.ProcessorCount), 1));
                previousCpu.Clear();
                foreach (var p in samples) previousCpu[p.Id] = p.Cpu;
                previousSample = now;
                long memory = samples.Sum(p => p.PrivateBytes) / 1048576;
                bool above = MemoryBudget > 0 && memory > MemoryBudget;
                if (above && ReleaseInactiveTab()) suspendedTabs++;
                if (watchingResources)
                    shell.CoreWebView2.PostWebMessageAsJson(json.Serialize(new { resources = new {
                        cpu, memory, cap = appliedCpu, capped = samples.Count(p => p.InJob),
                        processes = samples.Length, above, suspendedTabs
                    }}));
            }
            catch (COMException) { }
            catch (InvalidOperationException) { }
            finally { sampling = false; }
        }

        private bool ReleaseInactiveTab()
        {
            var tab = tabs.Where(t => t != current && t.Mode == "web" && t.Core != null && !t.View.Visible &&
                    IsWeb(t.Url) && !t.Busy && t.Downloads == 0 && !t.Core.IsDocumentPlayingAudio &&
                    t.InactiveSince != default(DateTime) && (DateTime.UtcNow - t.InactiveSince).TotalSeconds >= 30)
                .OrderBy(t => t.InactiveSince).FirstOrDefault();
            if (tab == null) return false;
            tab.View.Dispose();
            tab.View = null;
            tab.LowMemory = false;
            return true;
        }
    }
}
