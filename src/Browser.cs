using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

[assembly: AssemblyTitle("AILO")]
[assembly: AssemblyCompany("Cinailo Corp")]
[assembly: AssemblyProduct("AILO")]
[assembly: AssemblyDescription("Веб-браузер AILO для Windows")]
[assembly: AssemblyCopyright("© 2026 Cinailo Corp. Все права защищены.")]
[assembly: AssemblyVersion("0.6.1.0")]
[assembly: AssemblyFileVersion("0.6.1.0")]
[assembly: AssemblyInformationalVersion("0.6.1")]

namespace Ailo
{
    internal sealed partial class Browser : Form
    {
        private const string ShellUrl = "https://ailo.invalid/index.html";
        private readonly JavaScriptSerializer json = new JavaScriptSerializer();
        private readonly WebView2 shell = new WebView2();
        private CoreWebView2Environment environment;
        private int toolbar = 96;
        private bool ready;

        [STAThread]
        private static void Main(string[] args)
        {
            System.Net.ServicePointManager.SecurityProtocol = System.Net.SecurityProtocolType.Tls12;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var running = new System.Threading.Mutex(false,UpdateRelease.RunningMutex))
                new BrowserApplication().Run(args);
        }

        private Browser()
        {
            InitializeResourceControls();
            InitializeUpdates();
            Text = "AILO";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            StartPosition = FormStartPosition.CenterScreen;
            var area = Screen.FromPoint(Cursor.Position).WorkingArea;
            MinimumSize = new Size(690, 500);
            Size = new Size(Math.Min(1340, area.Width), Math.Min(850, area.Height));
            FormBorderStyle = FormBorderStyle.None;
            BackColor = Color.FromArgb(10, 12, 17);
            shell.DefaultBackgroundColor = BackColor;
            Controls.Add(shell);
            Controls.Add(webHint);
            Controls.Add(edges);
            shell.KeyDown += Shortcut;
            idle.Tick += TrimInactive;
            downloadRefresh.Tick += (s, e) => { downloadRefresh.Stop(); PublishDownloads(); };
            FormClosed += (s, e) => { downloadRefresh.Dispose(); CloseSpeech(); };
            navigationSync.Tick += (s, e) => { navigationSync.Stop(); Sync(); };
            FormClosed += (s, e) => navigationSync.Dispose();
            FormClosed += (s, e) => { idle.Dispose(); suggestionsClient.Dispose(); };
            Shown += Initialize;
        }

        private async void Initialize(object sender, EventArgs args)
        {
            try
            {
                string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Cinailo", "AILO");
#if SMOKE
                root = Environment.GetEnvironmentVariable("AILO_TEST_PROFILE");
#endif
                LoadDownloads(root);
                LoadSitePermissions(root);
                CoreWebView2EnvironmentOptions mediaOptions = null;
#if SMOKE
                if (Environment.GetEnvironmentVariable("AILO_TEST_PHASE").StartsWith("privacy"))
                    mediaOptions = CreateSyntheticMicrophone(root);
#endif
                var ui = await CoreWebView2Environment.CreateAsync(null, Path.Combine(root, "Interface"),mediaOptions);
                await shell.EnsureCoreWebView2Async(ui);
                environment = await CoreWebView2Environment.CreateAsync(null, Path.Combine(root, "Sites"),mediaOptions);
                var core = shell.CoreWebView2;
                core.Profile.IsGeneralAutofillEnabled = false;
                core.Profile.IsPasswordAutosaveEnabled = false;
                core.SetVirtualHostNameToFolderMapping("ailo.invalid", Path.Combine(Application.StartupPath, "ui"), CoreWebView2HostResourceAccessKind.Deny);
                core.Settings.IsNonClientRegionSupportEnabled = true;
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.IsZoomControlEnabled = false;
                core.Settings.IsPinchZoomEnabled = false;
                core.Settings.AreBrowserAcceleratorKeysEnabled = false;
                core.Settings.AreDevToolsEnabled = false;
                shell.AllowExternalDrop = false;
                core.NavigationStarting += (s, e) => { e.Cancel = e.Uri != ShellUrl; };
                core.NewWindowRequested += (s, e) => { e.Handled = true; };
                core.WebMessageReceived += Receive;
                core.PermissionRequested += CheckShellPermission;
#if SMOKE
                await WatchStartup(core);
#endif
                core.Navigate(ShellUrl);
#if SMOKE
                await Smoke();
#endif
            }
            catch (Exception ex)
            {
#if SMOKE
                Console.Error.WriteLine(ex);
                Environment.ExitCode = 1;
#else
                MessageBox.Show("Не удалось запустить AILO. Проверьте WebView2 Runtime и файлы приложения.\n\n" + ex.Message, "AILO");
#endif
                Close();
            }
        }

        public sealed class Command
        {
            public string action { get; set; }
            public int id { get; set; }
            public string url { get; set; }
            public string provider { get; set; }
            public int height { get; set; }
            public bool light { get; set; }
            public bool motion { get; set; }
            public int x { get; set; }
            public int y { get; set; }
            public Preferences prefs { get; set; }
            public string[] urls { get; set; }
        }

        private void Receive(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (e.Source != ShellUrl) return;
            var cmd = json.Deserialize<Command>(e.WebMessageAsJson);
            switch (cmd.action)
            {
                case "suggest": FetchSuggestions(cmd); break;
                case "checkUpdate": CheckUpdate(true); break;
                case "voicePrepare": BeginDictation(cmd); break;
                case "voiceAudio": Transcribe(cmd); break;
                case "voiceCancel": if (cmd.id == voiceRequest) voiceRequest = 0; break;
                case "permissionsList": PublishPermissions(); break;
                case "permissionEdit": EditSitePermission(cmd); break;
                case "downloadList": PublishDownloads(); break;
                case "showDownload": case "cancelDownload": case "removeDownload":
                    DownloadAction(cmd.action,cmd.url);
                    break;
                case "cancelSuggest": CancelSuggestions(); break;
                case "resources":
                    watchingResources = cmd.id == 1;
                    UpdateResourceControls();
                    break;
                case "ready":
                    ready = true;
                    ConfigureUpdates();
                    Restore(cmd);
                    OpenPending();
                    WarmFirstPage();
                    break;
                case "configure":
                    if (cmd.prefs == null) break;
                    bool changeZoom = preferences == null || cmd.prefs.zoom != preferences.zoom;
                    preferences = cmd.prefs;
                    idle.Interval = preferences.game ? 2000 : 15000;
                    foreach (var tab in tabs) Configure(tab, changeZoom);
                    UpdateResourceControls();
                    ConfigureUpdates();
                    break;
                case "layout":
                    WindowAnimation(cmd.motion);
                    toolbar = Math.Max(70, Math.Min(500, cmd.height));
                    BackColor = cmd.light ? Color.FromArgb(235, 239, 247) : Color.FromArgb(10, 12, 17);
                    LayoutViews();
                    break;
                case "min": WindowState = FormWindowState.Minimized; break;
                case "hint":
                    if (current != null && current.Id == cmd.id && current.Mode == "web")
                        ShowWebHint(cmd.url);
                    break;
                case "max": ToggleSize(); break;
                case "followPointer":
                    if (ContainsFocus && cmd.x > 0 && cmd.x < shell.Width && cmd.y > 0 && cmd.y < toolbar)
                        Cursor.Position = shell.PointToScreen(new Point(cmd.x, cmd.y));
                    break;
                case "defaults":
                    System.Diagnostics.Process.Start("ms-settings:defaultapps?registeredAppUser=AILO");
                    break;
                case "exit": BeginInvoke(new Action(Close)); break;
                case "dismiss": if (commandsOpen) ToggleCommands(false); break;
                case "select": SelectTab(tabs.Find(t => t.Id == cmd.id)); break;
                case "close": CloseTab(tabs.Find(t => t.Id == cmd.id)); break;
                case "go": if (IsWeb(cmd.url)) Navigate(current, cmd.url); break;
                default: ActionFor(cmd.action); break;
            }
        }

        private void ActionFor(string action)
        {
            if (current == null) return;
            if (action == "commands") { ToggleCommands(!commandsOpen); return; }
            if (commandsOpen) ToggleCommands(false);
            var core = current.Core;
            switch (action)
            {
                case "reopen":
                    if (recent.Count > 0) { AddTab(null); Navigate(current, recent.Pop()); }
                    break;
                case "duplicate":
                    if (current.Mode == "web") { string url = current.Url; AddTab(null); Navigate(current, url); }
                    break;
                case "pin":
                    if (current.Mode == "web") shell.CoreWebView2.PostWebMessageAsJson("{\"pin\":true}");
                    break;
                case "new": AddTab(null); ActionFor("address"); break;
                case "saveBookmark":
                    if (current.Mode == "web" && IsWeb(current.Url))
                        shell.CoreWebView2.PostWebMessageAsJson(json.Serialize(new { bookmark = new { url = current.Url, title = TabTitle(current) } }));
                    break;
                case "findPage":
                    if (current.Mode == "web" && core != null) FindInPage(core, "");
                    break;
                case "settings":
                    var page = tabs.Find(t => t.Mode == action);
                    if (page == null) AddTab(action);
                    else SelectTab(page);
                    break;
                case "history": case "downloads": case "bookmarks":
                    var library = tabs.Find(t => t.Mode == "history" || t.Mode == "downloads" || t.Mode == "bookmarks");
                    if (library == null) AddTab(action);
                    else
                    {
                        library.Mode = action;
                        SelectTab(library);
                    }
                    break;
                case "next": case "previous":
                    int offset = action == "next" ? 1 : -1;
                    SelectTab(tabs[(tabs.IndexOf(current) + offset + tabs.Count) % tabs.Count]);
                    break;
                case "closeCurrent": CloseTab(current); break;
                case "address":
                    shell.Focus();
                    shell.CoreWebView2.PostWebMessageAsJson("{\"focus\":true}");
                    break;
                case "back":
                    if (current.Mode != "web") return;
                    if (core != null && core.CanGoBack) core.GoBack();
                    else { current.Mode = "home"; SelectTab(current); }
                    break;
                case "forward":
                    if (current.Mode == "home" && current.View != null)
                    {
                        current.Mode = "web";
                        SelectTab(current);
                    }
                    else if (core != null && core.CanGoForward) core.GoForward();
                    break;
                case "stop": if (core != null) core.Stop(); break;
                case "reload": if (current.Mode == "web" && core != null) core.Reload(); break;
            }
        }

        private void Shortcut(object sender, KeyEventArgs e)
        {
            string action;
            switch (e.KeyData)
            {
                case Keys.Control | Keys.T: action = "new"; break;
                case Keys.Control | Keys.Shift | Keys.T: action = "reopen"; break;
                case Keys.Control | Keys.K: action = "commands"; break;
                case Keys.Control | Keys.D: action = "pin"; break;
                case Keys.Control | Keys.Shift | Keys.D: action = "saveBookmark"; break;
                case Keys.Control | Keys.H: action = "history"; break;
                case Keys.Control | Keys.J: action = "downloads"; break;
                case Keys.Control | Keys.F: action = "findPage"; break;
                case Keys.Control | Keys.Shift | Keys.O: action = "bookmarks"; break;
                case Keys.Control | Keys.W: case Keys.Control | Keys.F4: action = "closeCurrent"; break;
                case Keys.Control | Keys.L: case Keys.Alt | Keys.D: action = "address"; break;
                case Keys.Control | Keys.Tab: action = "next"; break;
                case Keys.Control | Keys.Shift | Keys.Tab: action = "previous"; break;
                case Keys.Control | Keys.Oemcomma: action = "settings"; break;
                case Keys.Alt | Keys.Left: action = "back"; break;
                case Keys.Alt | Keys.Right: action = "forward"; break;
                case Keys.F5: case Keys.Control | Keys.R: action = "reload"; break;
                default: return;
            }
            e.Handled = true;
            BeginInvoke(new Action(() => ActionFor(action)));
        }

        private static async void FindInPage(CoreWebView2 core, string text)
        {
            try
            {
                var options = core.Environment.CreateFindOptions();
                options.FindTerm = text;
                options.ShouldHighlightAllMatches = true;
                await core.Find.StartAsync(options);
            }
            catch (System.Runtime.InteropServices.COMException) { }
            catch (InvalidOperationException) { }
        }

        private void LayoutViews()
        {
            if (WindowState == FormWindowState.Minimized || shell == null) return;
            webHint.Hide();
            Rectangle area = ClientRectangle;
            edges.Visible = WindowState == FormWindowState.Normal;
            edges.Bounds = area;
            shell.Bounds = area;
            if (current != null && current.View != null)
                current.View.Bounds = new Rectangle(area.X, area.Y + toolbar, area.Width, Math.Max(1, area.Height - toolbar));
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutViews();
            if (ready && lastState != WindowState)
            {
                lastState = WindowState;
                Sync();
            }
        }
    }
}
