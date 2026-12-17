using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace Ailo
{
    internal static class UpdateWorker
    {
        private static int Main(string[] args)
        {
            int parent;
            long size;
            if (args.Length != 4 || !Int32.TryParse(args[0],out parent) || parent < 1 ||
                !Int64.TryParse(args[3],out size)) return 1;
            return Install(UpdateRelease.CacheRoot(),parent,UpdateRelease.StableVersion(args[1]),args[2],size);
        }

        internal static int Install(string root, int parent, Version version, string hash, long size,
            string runningMutex = UpdateRelease.RunningMutex)
        {
            if (version == null || !UpdateRelease.ValidHash(hash)) return 1;
            string folder = Path.Combine(root,version.ToString(3));
            string installer = Path.Combine(folder,UpdateRelease.AssetName);
            try
            {
                try
                {
                    using (var app = Process.GetProcessById(parent))
                        if (!app.WaitForExit(60000)) return 2;
                }
                catch (ArgumentException) { }
                Mutex running;
                if (Mutex.TryOpenExisting(runningMutex,out running))
                {
                    running.Dispose();
                    return 2;
                }
                using (var source = File.OpenRead(installer))
                {
                    if (!UpdateRelease.VerifyInstaller(installer,version,hash,size)) return 3;
                    string arguments = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /NOCLOSEAPPLICATIONS /NORESTARTAPPLICATIONS /LOG=\"" +
                        Path.Combine(folder,"setup.log") + "\"";
                    using (var setup = Process.Start(new ProcessStartInfo(installer,arguments) { UseShellExecute=false, CreateNoWindow=true, WorkingDirectory=folder }))
                    {
                        setup.WaitForExit();
                        if (setup.ExitCode != 0) return setup.ExitCode;
                    }
                }
                File.Delete(installer);
                return 0;
            }
            catch (Exception ex)
            {
                try { File.AppendAllText(Path.Combine(folder,"update-error.log"),DateTime.UtcNow.ToString("u")+" "+ex.Message+Environment.NewLine); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                return 4;
            }
        }
    }
}
