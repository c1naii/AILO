using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace Ailo
{
    internal sealed partial class Browser
    {
        public sealed class DownloadRecord
        {
            public string id { get; set; }
            public string name { get; set; }
            public string path { get; set; }
            public string state { get; set; }
            public long received { get; set; }
            public ulong? total { get; set; }
            public long time { get; set; }
        }

        private readonly List<DownloadRecord> downloads = new List<DownloadRecord>();
        private readonly Dictionary<string,CoreWebView2DownloadOperation> activeDownloads = new Dictionary<string,CoreWebView2DownloadOperation>();
        private readonly Timer downloadRefresh = new Timer { Interval = 350 };
        private string downloadsFile;

        private void LoadDownloads(string root)
        {
            downloadsFile = Path.Combine(root, "downloads.json");
            try
            {
                if (File.Exists(downloadsFile))
                    downloads.AddRange(json.Deserialize<List<DownloadRecord>>(File.ReadAllText(downloadsFile)) ?? new List<DownloadRecord>());
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            foreach (var item in downloads.Where(d => d.state == "active"))
                item.state = "interrupted";
        }

        private void SaveDownloads()
        {
            for (int i = downloads.Count - 1; i >= 250; i--)
                if (!activeDownloads.ContainsKey(downloads[i].id)) downloads.RemoveAt(i);
            try
            {
                string temporary = downloadsFile + ".tmp";
                File.WriteAllText(temporary,json.Serialize(downloads));
                if (File.Exists(downloadsFile)) File.Replace(temporary,downloadsFile,null);
                else File.Move(temporary,downloadsFile);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private void PublishDownloads()
        {
            if (ready && !IsDisposed && !Disposing)
                shell.CoreWebView2.PostWebMessageAsJson(json.Serialize(new {
                    downloads = current != null && current.Mode == "downloads" ? downloads.ToArray() : null,
                    downloadCount = activeDownloads.Count
                }));
        }

        private void TrackDownload(Tab tab, CoreWebView2DownloadStartingEventArgs e)
        {
            e.Handled = true;
            var operation = e.DownloadOperation;
            var item = new DownloadRecord {
                id = Guid.NewGuid().ToString("N"), state = "active",
                name = Path.GetFileName(e.ResultFilePath), path = e.ResultFilePath,
                time = (long)(DateTime.UtcNow - new DateTime(1970,1,1)).TotalMilliseconds
            };
            downloads.Insert(0,item);
            activeDownloads.Add(item.id,operation);
            tab.Downloads++;
            EventHandler<object> stateChanged = null;
            EventHandler<object> bytesChanged = (sender,args) => {
                item.received = operation.BytesReceived;
                item.total = operation.TotalBytesToReceive;
                if (current != null && current.Mode == "downloads") downloadRefresh.Start();
            };
            stateChanged = (sender,args) => {
                if (operation.State == CoreWebView2DownloadState.InProgress) return;
                operation.StateChanged -= stateChanged;
                operation.BytesReceivedChanged -= bytesChanged;
                activeDownloads.Remove(item.id);
                tab.Downloads--;
                item.received = operation.BytesReceived;
                item.total = operation.TotalBytesToReceive;
                item.path = operation.ResultFilePath;
                item.name = Path.GetFileName(item.path);
                item.state = operation.State == CoreWebView2DownloadState.Completed ? "done" :
                    operation.InterruptReason == CoreWebView2DownloadInterruptReason.UserCanceled ? "cancelled" : "interrupted";
                SaveDownloads();
                PublishDownloads();
            };
            operation.StateChanged += stateChanged;
            operation.BytesReceivedChanged += bytesChanged;
            if (operation.State != CoreWebView2DownloadState.InProgress) stateChanged(null,null);
            else { SaveDownloads(); PublishDownloads(); }
        }

        private void DownloadAction(string action, string id)
        {
            var item = downloads.Find(d => d.id == id);
            if (item == null) return;
            CoreWebView2DownloadOperation operation;
            if (activeDownloads.TryGetValue(id,out operation))
            {
                if (action == "cancelDownload") operation.Cancel();
                return;
            }
            if (action == "removeDownload")
            {
                downloads.Remove(item);
                SaveDownloads();
                PublishDownloads();
            }
            else if (action == "showDownload" && item.state == "done")
            {
                try
                {
                    if (File.Exists(item.path))
                        Process.Start("explorer.exe","/select,\"" + Path.GetFullPath(item.path) + "\"");
                    else
                        shell.CoreWebView2.PostWebMessageAsJson(json.Serialize(new { libraryStatus = "Файл перемещён или удалён." }));
                }
                catch (IOException) { DownloadError(); }
                catch (System.ComponentModel.Win32Exception) { DownloadError(); }
                catch (ArgumentException) { DownloadError(); }
            }
        }
        private void DownloadError()
        {
            shell.CoreWebView2.PostWebMessageAsJson(json.Serialize(new { libraryStatus = "Не удалось показать файл." }));
        }
    }
}
