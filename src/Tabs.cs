using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Ailo
{
    internal sealed partial class Browser
    {
        private sealed class Tab
        {
            public int Id;
            public string Mode, Url = "", Title = "", Favicon = "";
            public bool Busy;
            public string LocalPage;
            public DateTime InactiveSince;
            public bool LowMemory;
            public int Downloads;
            public WebView2 View;
            public CoreWebView2 Core { get { return View == null ? null : View.CoreWebView2; } }
        }

        private readonly List<Tab> tabs = new List<Tab>();
        private readonly Stack<string> recent = new Stack<string>();
        private Tab current;
        private int lastId;
        private readonly Timer idle = new Timer { Interval = 15000 };
        private readonly Timer navigationSync = new Timer { Interval = 25 };
        private WebView2 spareView;
        private bool firstNavigation;

        private async void WarmFirstPage()
        {
            await System.Threading.Tasks.Task.Delay(650);
            if (firstNavigation || IsDisposed || Disposing || MemoryBudget > 0) return;
            var view = new WebView2 { DefaultBackgroundColor = BackColor, Visible = false, Bounds = ClientRectangle };
            spareView = view;
            Controls.Add(view);
            try { await view.EnsureCoreWebView2Async(environment); }
            catch (Exception)
            {
                if (spareView == view) ReleaseSpareView();
            }
        }

        private void ReleaseSpareView()
        {
            var view = spareView;
            spareView = null;
            if (view != null) view.Dispose();
        }

        private void QueueNavigationSync()
        {
            if (!navigationSync.Enabled) navigationSync.Start();
        }

        private void TrimInactive(object sender, EventArgs e)
        {
            bool waiting = false;
            foreach (var tab in tabs)
            {
                if (tab.Core == null || tab.View.Visible || tab.LowMemory || tab.InactiveSince == default(DateTime)) continue;
                int seconds = preferences != null && preferences.game ? 5 : 30;
                if ((DateTime.UtcNow - tab.InactiveSince).TotalSeconds < seconds || tab.Busy || tab.Core.IsDocumentPlayingAudio)
                {
                    waiting = true;
                    continue;
                }
                tab.Core.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;
                tab.LowMemory = true;
            }
            if (!waiting) idle.Stop();
        }

        private static bool IsWeb(string address)
        {
            Uri uri;
            return Uri.TryCreate(address, UriKind.Absolute, out uri) &&
                (uri.Scheme == "https" || uri.Scheme == "http") && uri.UserInfo.Length == 0;
        }

        private void AddTab(string mode)
        {
            var tab = new Tab { Id = ++lastId, Mode = mode ?? "home" };
            tabs.Add(tab);
            SelectTab(tab);
        }

        private void SelectTab(Tab tab)
        {
            if (tab == null) return;
            if (commandsOpen) ToggleCommands(false);
            // Restored background tabs allocate a WebView only when selected.
            if (tab.Mode == "web" && tab.View == null)
            {
                Navigate(tab, tab.Url);
                return;
            }
            var old = current;
            current = tab;
            if (preferences != null && preferences.game && preferences.gameMute)
            {
                if (old != null) Configure(old, false);
                Configure(tab, false);
            }
            LayoutViews();
            if (old != null && old.View != null && (old != tab || tab.Mode != "web"))
            {
                old.View.Hide();
                old.InactiveSince = DateTime.UtcNow;
                idle.Start();
            }
            if (tab.View != null)
            {
                if (tab.Mode == "web" && tab.LowMemory)
                {
                    tab.Core.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal;
                    tab.LowMemory = false;
                }
                tab.View.Visible = tab.Mode == "web";
                if (tab.View.Visible) { tab.View.BringToFront(); edges.BringToFront(); tab.View.Focus(); }
            }
            if (tab.Mode != "web") shell.Focus();
            Sync();
        }

        private void CloseTab(Tab tab)
        {
            if (tab == null) return;
            int index = tabs.IndexOf(tab);
            if (tab.Mode == "web" && IsWeb(tab.Url)) recent.Push(tab.Url);
            tabs.Remove(tab);
            if (tab.View != null) { tab.View.Dispose(); tab.View = null; }
            if (tabs.Count == 0) AddTab(null);
            else if (tab == current) SelectTab(tabs[Math.Min(index, tabs.Count - 1)]);
            else Sync();
        }

        private async void Navigate(Tab tab, string url)
        {
            firstNavigation = true;
            tab.Mode = "web";
            tab.Busy = true;
            tab.Url = url;
            if (url.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) tab.LocalPage = url;
            try
            {
                if (tab.View == null)
                {
                    var view = spareView;
                    spareView = null;
                    if (view == null)
                    {
                        view = new WebView2 { DefaultBackgroundColor = BackColor };
                        Controls.Add(view);
                    }
                    tab.View = view;
                    view.KeyDown += Shortcut;
                    SelectTab(tab);
                    await view.EnsureCoreWebView2Async(environment);
                    if (view.IsDisposed || tab.View != view) return;
                    BindPage(tab, view.CoreWebView2);
                    if (permissionsUpgrade == null) permissionsUpgrade = ImportSitePermissions(tab.Core.Profile);
                    await permissionsUpgrade;
                    if (view.IsDisposed || tab.View != view) return;
                }
                else
                {
                    SelectTab(tab);
                    if (tab.Core == null) return;
                }
                tab.Core.Navigate(tab.Url);
            }
            catch (Exception ex)
            {
                if (IsDisposed || !tabs.Contains(tab)) return;
                tab.Busy = false;
                if (tab.View != null) tab.View.Dispose();
                tab.View = null;
                tab.Mode = "home";
                SelectTab(current);
                MessageBox.Show("Не удалось открыть страницу.\n" + ex.Message, "AILO");
            }
        }

        private void BindPage(Tab tab, CoreWebView2 core)
        {
            core.Settings.IsWebMessageEnabled = false;
            core.Settings.AreHostObjectsAllowed = false;
            Configure(tab, true);
            core.PermissionRequested += (s,e) => CheckPermission(tab,e);
            core.DownloadStarting += (s, e) => TrackDownload(tab,e);
            core.StatusBarTextChanged += (s, e) => {
                if (current == tab && tab.Mode == "web" && preferences.statusBar)
                    ShowWebHint(core.StatusBarText);
            };
            core.NavigationStarting += (s, e) => {
                if (!IsWeb(e.Uri) && e.Uri != tab.LocalPage) { e.Cancel = true; return; }
                if (current == tab) webHint.Hide();
                tab.Busy = true;
                tab.Url = e.Uri;
                QueueNavigationSync();
            };
            core.NavigationCompleted += (s, e) => {
                tab.Busy = false;
                if (IsWeb(core.Source) || core.Source == tab.LocalPage) tab.Url = core.Source;
                if (e.IsSuccess && IsWeb(tab.Url))
                    shell.CoreWebView2.PostWebMessageAsJson(json.Serialize(new { visit = new { url = tab.Url, title = core.DocumentTitle } }));
                QueueNavigationSync();
            };
            core.SourceChanged += (s, e) => {
                if (core.Source == tab.Url || (!IsWeb(core.Source) && core.Source != tab.LocalPage)) return;
                tab.Url = core.Source;
                QueueNavigationSync();
            };
            core.DocumentTitleChanged += (s, e) => {
                var title = core.DocumentTitle;
                tab.Title = title.Substring(0, Math.Min(title.Length, 180));
                QueueNavigationSync();
            };
            core.HistoryChanged += (s, e) => QueueNavigationSync();
            core.FaviconChanged += async (s, e) => {
                string uri = core.FaviconUri;
                tab.Favicon = "";
                try
                {
                    using (var stream = await core.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png))
                    using (var data = new MemoryStream())
                    {
                        if (stream == null || tab.View == null || tab.View.IsDisposed || uri != core.FaviconUri) return;
                        stream.CopyTo(data);
                        if (data.Length > 0 && data.Length < 32768)
                            tab.Favicon = "data:image/png;base64," + Convert.ToBase64String(data.ToArray());
                    }
                }
                catch (System.Runtime.InteropServices.COMException) { return; }
                catch (InvalidOperationException) { return; }
                Sync();
            };
            core.NewWindowRequested += (s, e) => {
                e.Handled = true;
                string link = e.Uri;
                if (e.IsUserInitiated && IsWeb(link))
                    BeginInvoke(new Action(() => { AddTab(null); Navigate(current, link); }));
            };
            core.WindowCloseRequested += (s, e) => BeginInvoke(new Action(() => {
                if (tabs.Contains(tab)) CloseTab(tab);
            }));
#if SMOKE
            BindFixtures(core);
            core.Profile.DefaultDownloadFolderPath = Path.Combine(Path.GetDirectoryName(downloadsFile),"TestDownloads");
#endif
        }

        private static string TabTitle(Tab t)
        {
            switch (t.Mode)
            {
                case "home": return "Новая вкладка";
                case "settings": return "Настройки";
                case "history": return "История";
                case "downloads": return "Загрузки";
                case "bookmarks": return "Закладки";
                default: return String.IsNullOrWhiteSpace(t.Title) ? new Uri(t.Url).Host : t.Title;
            }
        }

        private void Sync()
        {
            if (!ready || current == null || Disposing || IsDisposed) return;
            bool web = current.Mode == "web";
            var state = new {
                active = current.Id,
                mode = current.Mode,
                address = web ? current.Url : "",
                back = web,
                forward = web ? current.Core != null && current.Core.CanGoForward : current.View != null,
                busy = web && current.Busy,
                maximized = WindowState == FormWindowState.Maximized,
                canReopen = recent.Count > 0,
                tabs = tabs.Select(t => new {
                    id = t.Id, mode = t.Mode,
                    url = t.Mode == "web" && t.Url != t.LocalPage ? t.Url : "",
                    title = TabTitle(t),
                    favicon = t.Mode == "web" ? t.Favicon : "",
                    busy = t.Mode == "web" && t.Busy
                }).ToArray()
            };
            shell.CoreWebView2.PostWebMessageAsJson(json.Serialize(state));
        }
    }
}
