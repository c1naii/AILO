using System;
using System.Linq;
using Microsoft.Web.WebView2.Core;

namespace Ailo
{
    internal sealed partial class Browser
    {
        public sealed class Preferences
        {
            public int zoom { get; set; }
            public bool muted { get; set; }
            public bool autoUpdate { get; set; }
            public bool game { get; set; }
            public bool gameMute { get; set; }
            public int cpuLimit { get; set; }
            public int ramLimit { get; set; }
            public bool autofill { get; set; }
            public bool passwords { get; set; }
            public bool statusBar { get; set; }
            public bool gestures { get; set; }
            public bool scripts { get; set; }
            public bool blockNotifications { get; set; }
            public bool blockLocation { get; set; }
            public bool blockMedia { get; set; }
            public bool blockMicrophone { get; set; }
            public string voiceConsent { get; set; }
            public string tracking { get; set; }
            public string siteTheme { get; set; }
        }

        private Preferences preferences;
        private bool commandsOpen;

        private void Configure(Tab tab, bool changeZoom)
        {
            var core = tab.Core;
            var p = preferences;
            if (core == null || p == null) return;
            if (changeZoom) tab.View.ZoomFactor = Math.Max(50, Math.Min(200, p.zoom)) / 100.0;
            core.IsMuted = p.muted || (p.game && p.gameMute && tab != current);
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsSwipeNavigationEnabled = p.gestures;
            core.Settings.IsScriptEnabled = p.scripts;
            var profile = core.Profile;
            profile.IsGeneralAutofillEnabled = p.autofill;
            profile.IsPasswordAutosaveEnabled = p.passwords;
            profile.PreferredColorScheme = p.siteTheme == "dark" ? CoreWebView2PreferredColorScheme.Dark :
                p.siteTheme == "light" ? CoreWebView2PreferredColorScheme.Light : CoreWebView2PreferredColorScheme.Auto;
            profile.PreferredTrackingPreventionLevel = p.tracking == "strict" ? CoreWebView2TrackingPreventionLevel.Strict :
                p.tracking == "basic" ? CoreWebView2TrackingPreventionLevel.Basic : CoreWebView2TrackingPreventionLevel.Balanced;
        }

        private void Restore(Command cmd)
        {
            if (current != null) { Sync(); return; }
            if (cmd.urls != null)
            {
                foreach (var url in cmd.urls.Where(IsWeb))
                    tabs.Add(new Tab { Id = ++lastId, Mode = "web", Url = url });
            }
            if (tabs.Count == 0) AddTab(null);
            else SelectTab(tabs[Math.Max(0, Math.Min(cmd.id, tabs.Count - 1))]);
        }

        private void ToggleCommands(bool show)
        {
            webHint.Hide();
            commandsOpen = show;
            if (show)
            {
                if (current.View != null) current.View.Hide();
                shell.Focus();
            }
            else if (current.Mode == "web" && current.View != null)
            {
                current.View.Show();
                current.View.Focus();
            }
            shell.CoreWebView2.PostWebMessageAsJson(json.Serialize(new { commands = show }));
        }
    }
}
