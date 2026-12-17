using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualBasic.ApplicationServices;

namespace Ailo
{
    // Windows passes the requested URL or HTML path as one quoted argument.
    internal sealed partial class Browser
    {
        private readonly Queue<string> pending = new Queue<string>();

        private sealed class BrowserApplication : WindowsFormsApplicationBase
        {
            public BrowserApplication() { IsSingleInstance = true; }
            protected override void OnCreateMainForm()
            {
                var browser = new Browser();
                MainForm = browser;
                browser.QueuePage(CommandLineArgs.FirstOrDefault());
            }
            protected override void OnStartupNextInstance(StartupNextInstanceEventArgs e)
            {
                var browser = (Browser)MainForm;
                browser.QueuePage(e.CommandLine.FirstOrDefault());
                if (browser.WindowState == FormWindowState.Minimized)
                    browser.WindowState = FormWindowState.Normal;
                e.BringToForeground = true;
                base.OnStartupNextInstance(e);
            }
        }

        private static string ExternalPage(string value)
        {
            if (IsWeb(value)) return new Uri(value).AbsoluteUri;
            Uri file;
            if (!Uri.TryCreate(value, UriKind.Absolute, out file) || !file.IsFile || file.IsUnc ||
                file.Host.Length != 0 || !File.Exists(file.LocalPath)) return null;
            var ext = Path.GetExtension(file.LocalPath).ToLowerInvariant();
            return ext == ".html" || ext == ".htm" ? file.AbsoluteUri : null;
        }

        private void QueuePage(string value)
        {
            string url = ExternalPage(value);
            if (url == null) return;
            pending.Enqueue(url);
            if (ready) OpenPending();
        }

        private void OpenPending()
        {
            while (pending.Count != 0)
            {
                if (current.Mode != "home" || current.View != null) AddTab(null);
                Navigate(current, pending.Dequeue());
            }
        }
    }
}
