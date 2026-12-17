using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace Ailo
{
    internal sealed partial class Browser
    {
        public sealed class SitePermission
        {
            public string id { get; set; }
            public string origin { get; set; }
            public string kind { get; set; }
            public bool allowed { get; set; }
        }

        private readonly List<SitePermission> sitePermissions = new List<SitePermission>();
        private string permissionsFile;
        private Task permissionsUpgrade;
        private bool permissionPromptOpen;
#if SMOKE
        private Form testPermissionPrompt;
#endif

        private static string ManagedKind(CoreWebView2PermissionKind kind)
        {
            if (kind == CoreWebView2PermissionKind.Microphone) return "microphone";
            if (kind == CoreWebView2PermissionKind.Geolocation) return "location";
            return null;
        }

        private bool AccessBlocked(string kind)
        {
            return preferences != null && (kind == "microphone" ? preferences.blockMicrophone : preferences.blockLocation);
        }

        private void LoadSitePermissions(string root)
        {
            permissionsFile = Path.Combine(root,"site-permissions.json");
            try
            {
                if (File.Exists(permissionsFile))
                    sitePermissions.AddRange((json.Deserialize<List<SitePermission>>(File.ReadAllText(permissionsFile)) ?? new List<SitePermission>())
                        .Where(p => p != null && (p.kind == "microphone" || p.kind == "location") && IsWeb(p.origin)));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
        }

        private void SaveSitePermissions()
        {
            try
            {
                string temporary = permissionsFile+".tmp";
                File.WriteAllText(temporary,json.Serialize(sitePermissions));
                if (File.Exists(permissionsFile)) File.Replace(temporary,permissionsFile,null);
                else File.Move(temporary,permissionsFile);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private void RememberPermission(string origin,string kind,bool allowed)
        {
            var decision = sitePermissions.Find(p=>p.origin == origin && p.kind == kind);
            if (decision == null)
            {
                decision = new SitePermission { id = Guid.NewGuid().ToString("N"),origin = origin,kind = kind };
                sitePermissions.Add(decision);
            }
            decision.allowed = allowed;
            SaveSitePermissions();
        }

        private async Task ImportSitePermissions(CoreWebView2Profile profile)
        {
            try
            {
                foreach (var old in await profile.GetNonDefaultPermissionSettingsAsync())
                {
                    string kind = ManagedKind(old.PermissionKind);
                    if (kind == null || !IsWeb(old.PermissionOrigin)) continue;
                    string origin = new Uri(old.PermissionOrigin).GetLeftPart(UriPartial.Authority);
                    if (!sitePermissions.Any(p=>p.origin == origin && p.kind == kind))
                        RememberPermission(origin,kind,old.PermissionState == CoreWebView2PermissionState.Allow);
                    await profile.SetPermissionStateAsync(old.PermissionKind,old.PermissionOrigin,CoreWebView2PermissionState.Default);
                }
            }
            catch (System.Runtime.InteropServices.COMException) { }
        }

        private void PublishPermissions()
        {
            if (ready && !IsDisposed && !Disposing)
                shell.CoreWebView2.PostWebMessageAsJson(json.Serialize(new { permissions = sitePermissions }));
        }

        private void EditSitePermission(Command cmd)
        {
            var permission = sitePermissions.Find(p=>p.id == cmd.url);
            if (permission == null) return;
            if (cmd.id == 0) sitePermissions.Remove(permission);
            else permission.allowed = cmd.id == 1;
            SaveSitePermissions();
            PublishPermissions();
        }

        private void CheckPermission(Tab tab, CoreWebView2PermissionRequestedEventArgs e)
        {
            string kind = ManagedKind(e.PermissionKind);
            if (kind == null)
            {
                if (preferences != null && ((preferences.blockNotifications && e.PermissionKind == CoreWebView2PermissionKind.Notifications) ||
                        (preferences.blockMedia && e.PermissionKind == CoreWebView2PermissionKind.Camera)))
                {
                    e.SavesInProfile = false;
                    e.State = CoreWebView2PermissionState.Deny;
                }
                return;
            }
            e.SavesInProfile = false;
            Uri uri;
            if (AccessBlocked(kind) || !Uri.TryCreate(e.Uri,UriKind.Absolute,out uri) || !IsWeb(e.Uri))
            {
                e.State = CoreWebView2PermissionState.Deny;
                return;
            }
            string origin = uri.GetLeftPart(UriPartial.Authority);
            var prior = sitePermissions.Find(p=>p.origin == origin && p.kind == kind);
            if (prior != null)
            {
                e.State = prior.allowed ? CoreWebView2PermissionState.Allow : CoreWebView2PermissionState.Deny;
                return;
            }
            if (tab != current || !tab.View.Visible || permissionPromptOpen)
            {
                e.State = CoreWebView2PermissionState.Deny;
                return;
            }
            permissionPromptOpen = true;
            var deferral = e.GetDeferral();
            BeginInvoke(new Action(() => {
                try
                {
                    e.State = CoreWebView2PermissionState.Deny;
                    if (tab != current || tab.Core == null || !tab.View.Visible || AccessBlocked(kind)) return;
                    var result = AskSitePermission(origin,kind);
                    if (result != DialogResult.Yes && result != DialogResult.No) return;
                    bool allowed = result == DialogResult.Yes;
                    RememberPermission(origin,kind,allowed);
                    e.State = allowed ? CoreWebView2PermissionState.Allow : CoreWebView2PermissionState.Deny;
                }
                finally
                {
                    permissionPromptOpen = false;
                    deferral.Complete();
                }
            }));
        }

        private DialogResult AskSitePermission(string origin,string kind)
        {
            bool light = BackColor.GetBrightness() > .5;
            using (var prompt = new Form {
                Text = "AILO · Разрешение сайта", FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false,
                MinimizeBox = false, ShowInTaskbar = false, StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(410,170), Font = Font, BackColor = BackColor,
                ForeColor = light ? Color.FromArgb(21,32,56) : Color.WhiteSmoke
            })
            {
                var title = new Label { Text = kind == "microphone" ? "Доступ к микрофону" : "Доступ к геолокации",
                    Location = new Point(18,19), Size = new Size(371,23) };
                var site = new Label { Text = origin, Location = new Point(18,48), Size = new Size(371,26), AutoEllipsis = true };
                var hint = new Label { Text = "Решение сохраняется для этого сайта.", Location = new Point(18,77), Size = new Size(371,22) };
                var deny = new Button { Text = "Запретить", DialogResult = DialogResult.No,
                    Location = new Point(170,116), Size = new Size(104,32), FlatStyle = FlatStyle.Flat };
                var allow = new Button { Text = "Разрешить", DialogResult = DialogResult.Yes,
                    Location = new Point(284,116), Size = new Size(105,32), FlatStyle = FlatStyle.Flat };
                prompt.Controls.AddRange(new Control[]{title,site,hint,deny,allow});
                prompt.ActiveControl = deny;
#if SMOKE
                testPermissionPrompt = prompt;
                try { return prompt.ShowDialog(this); }
                finally { testPermissionPrompt = null; }
#else
                return prompt.ShowDialog(this);
#endif
            }
        }
    }
}
