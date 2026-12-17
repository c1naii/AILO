using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace Ailo
{
    internal sealed partial class Browser
    {
        private const string TestSite = "https://fixture.invalid/fixture.html";
        private void BindFixtures(CoreWebView2 core)
        {
            core.SetVirtualHostNameToFolderMapping("fixture.invalid", Path.GetFullPath("tests"), CoreWebView2HostResourceAccessKind.Deny);
        }

        private async Task WaitFor(Func<bool> condition, string message, int timeout = 7000)
        {
            var timer = Stopwatch.StartNew();
            while (!condition())
            {
                if (timer.ElapsedMilliseconds > timeout) throw new Exception(message);
                await Task.Delay(20);
            }
        }

        private Task<string> JS(string expression)
        {
            return shell.CoreWebView2.ExecuteScriptAsync(expression);
        }

        private async Task AssertUI(string expression, int attempts = 80)
        {
            for (int i = 0; i < attempts; i++)
            {
                if (await JS("Boolean(" + expression + ")") == "true") return;
                await Task.Delay(40);
            }
            throw new Exception("UI assertion failed: " + expression);
        }

        private async Task Picture(string name)
        {
            await AssertUI("!document.querySelector('#home').classList.contains('starting')");
            await Task.Delay(650);
            using (var file = File.Create(".build/" + name + ".png"))
                await shell.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, file);
        }

        private async Task Hover(CoreWebView2 core, string selector)
        {
            string point = await core.ExecuteScriptAsync(@"(()=>{const b=document.querySelector(" + json.Serialize(selector) + @").getBoundingClientRect();
                return {type:'mouseMoved',x:b.x+b.width/2,y:b.y+b.height/2}})()");
            await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent", point);
        }

        private async Task CheckHome()
        {
            await AssertUI(@"document.querySelector('h1').innerHTML==='AILO' && !document.querySelector('[title]') &&
                links.length===6 && links[5][1]==='https://cinailo.com/' &&
                document.querySelector('#links :nth-child(6).link').innerText.includes('Cinailo') &&
                document.querySelector('#links .link:last-child').innerText.includes('Добавить')");
            await JS("apply({clock:true})");
            await Hover(shell.CoreWebView2, "h1");
            await Hover(shell.CoreWebView2, "#links .link:nth-child(5) .tile");
            await AssertUI(@"(()=>{const el=document.querySelector('#hint'), rect=el.getBoundingClientRect();
                return el.classList.contains('visible') && el.textContent==='https://www.wikipedia.org/' &&
                rect.left===10 && Math.abs(innerHeight-rect.bottom-3)<1 &&
                document.querySelector('#timepiece').getBoundingClientRect().bottom < rect.top &&
                getComputedStyle(el).backgroundColor==='rgba(0, 0, 0, 0)' && getComputedStyle(el).backgroundImage==='none'})()");
            await Picture("hover");
            await Hover(shell.CoreWebView2, "h1");
            await AssertUI("!document.querySelector('#hint').classList.contains('visible')");
            if (Environment.GetEnvironmentVariable("AILO_ICON_TEST") == "1")
            {
                await JS(@"siteIcons[links[5][1]]='moon.png';
                    edit(-1);document.querySelector('#name').value='Spotify';
                    document.querySelector('#url').value='https://open.spotify.com/';
                    document.querySelector('#editForm').requestSubmit()");
                await AssertUI("links.length===7 && document.querySelectorAll('#links img').length===2 && document.querySelector('#links .link:nth-child(6) img')?.naturalWidth>=192", 450);
                await Hover(shell.CoreWebView2, "#links .link:nth-child(7) .tile");
                await Picture("icons");
                await JS("edit(6);document.querySelector('#remove').click()");
                Console.WriteLine("Shortcut icons verified");
            }
            await JS("apply({clock:false})");
            await AssertUI(@"(()=>{
                const custom=['My site','https://fixture.invalid/'];
                const old=[...links.slice(0,5),custom];
                localStorage.setItem('links',JSON.stringify(old));
                localStorage.removeItem('cinailoShortcutV1');
                const migrated=loadLinks();
                localStorage.removeItem('cinailoShortcutV1');
                const same=loadLinks();
                localStorage.setItem('links',JSON.stringify(old));
                const removed=loadLinks();
                localStorage.setItem('links',JSON.stringify(links));
                return migrated.length===7 && migrated[5][1]===links[5][1] && migrated[6][1]===custom[1] &&
                    same.length===7 && removed.length===6 && removed[5][1]===custom[1];
            })()");
        }

        private async Task Smoke()
        {
            Console.WriteLine("WebView2 " + environment.BrowserVersionString);
            await WaitFor(() => current != null, "Shell did not load");
            if (Environment.GetEnvironmentVariable("AILO_TEST_PHASE").StartsWith("privacy"))
            {
                await PrivacyTest(Environment.GetEnvironmentVariable("AILO_TEST_PHASE") != "privacy");
                Close();
                return;
            }
            if (Environment.GetEnvironmentVariable("AILO_TEST_PHASE").StartsWith("library"))
            {
                await LibraryTest(Environment.GetEnvironmentVariable("AILO_TEST_PHASE") == "library-restart");
                Close();
                return;
            }
            if (Environment.GetEnvironmentVariable("AILO_TEST_PHASE") == "desktop")
            {
                await DesktopTest();
                Close();
                return;
            }
            if (Environment.GetEnvironmentVariable("AILO_TEST_PHASE").StartsWith("options"))
            {
                await OptionsTest();
                Close();
                return;
            }
            await AssertUI("state.mode==='home' && document.querySelectorAll('.tab').length===1");
            if (Environment.GetEnvironmentVariable("AILO_TEST_PHASE") == "restart")
            {
                await AssertUI("prefs.theme==='light' && !prefs.glass && !prefs.motion && prefs.gradient && prefs.engine==='duck' && prefs.color1==='#009977' && prefs.color2==='#7722ff' && links.length===7");
                await Picture("light");
                Console.WriteLine("Restored preferences and shortcut");
                Close();
                return;
            }

            await AssertUI("prefs.theme==='dark' && prefs.glass && prefs.motion && prefs.engine==='google'");
            await Picture("home");
            await CheckHome();
            var originalSize = Size;
            Size = MinimumSize;
            await Picture("small");
            await AssertUI("document.querySelector('#links').scrollWidth <= document.querySelector('#links').clientWidth && document.querySelector('#links').scrollHeight <= document.querySelector('#links').clientHeight");
            Size = originalSize;
            await JS("document.querySelector('[data-action=max]').click()");
            await WaitFor(() => WindowState == FormWindowState.Maximized, "Maximize");
            await JS("document.querySelector('[data-action=max]').click()");
            await WaitFor(() => WindowState == FormWindowState.Normal, "Restore");
            await JS("document.querySelector('#engine').click(); document.querySelector('#engines [data-provider=duck]').click()");
            await AssertUI("prefs.engine==='duck' && document.querySelector('#query').placeholder.includes('DuckDuckGo')");
            await JS("document.querySelector('#engine').click(); document.querySelector('#engines [data-provider=google]').click()");
            var preparedView = spareView;
            if (preparedView == null || preparedView.CoreWebView2 == null) throw new Exception("First site view did not warm up");
            var firstNavigationTime = Stopwatch.StartNew();
            await JS("document.querySelector('#query').value='" + TestSite + "';document.querySelector('#submit').click()");
            await WaitFor(() => !current.Busy && current.Title == "AILO test", "Initial page");
            if (current.View != preparedView) throw new Exception("First navigation did not reuse the prepared view");
            Console.WriteLine("Prepared WebView2, local first navigation: " + firstNavigationTime.ElapsedMilliseconds + " ms");
            if (!current.View.Visible || current.View.Top != shell.Top + toolbar) throw new Exception("Site layout");
            await current.Core.CallDevToolsProtocolMethodAsync("Runtime.evaluate",
                "{\"expression\":\"new Promise(done=>requestAnimationFrame(()=>requestAnimationFrame(()=>done(true))))\",\"awaitPromise\":true}");
            await Hover(current.Core, "h1");
            await Hover(current.Core, "a");
            await WaitFor(() => webHint.Visible && webHint.Text.Contains("fixture.html?next"), "Link address on webpage");
            await Hover(current.Core, "h1");
            await WaitFor(() => !webHint.Visible, "Link hint hidden");
            await JS("document.querySelector('[data-action=back]').click()");
            await AssertUI("state.mode==='home' && state.forward");
            await JS("document.querySelector('[data-action=forward]').click()");
            await AssertUI("state.mode==='web'");
            await current.Core.ExecuteScriptAsync("document.querySelector('a').click()");
            await WaitFor(() => current.Title.EndsWith("?next") && !current.Busy, "Next page");
            await JS("document.querySelector('[data-action=back]').click()");
            await WaitFor(() => current.Url == TestSite && !current.Busy, "Back");
            await AssertUI("state.forward");
            await JS("document.querySelector('[data-action=forward]').click()");
            await WaitFor(() => current.Url.EndsWith("?next") && !current.Busy, "Forward");
            string visits = await current.Core.ExecuteScriptAsync("sessionStorage.visits");
            await AssertUI("!state.busy && state.address.endsWith('?next')");
            await JS("document.querySelector('[data-action=reload]').click()");
            await Task.Delay(450);
            await WaitFor(() => !current.Busy, "Reload timeout");
            if (visits == await current.Core.ExecuteScriptAsync("sessionStorage.visits")) throw new Exception("Reload");
            await JS("document.querySelector('#pin').click()");
            await current.Core.ExecuteScriptAsync("document.querySelector('input').value='kept'");
            for (int n = 2; n <= 8; n++)
            {
                await JS("document.querySelector('[data-action=new]').click()");
                await AssertUI("state.mode==='home' && state.tabs.length===" + n);
                await AssertUI("document.activeElement.id === 'address'");
                await JS("document.querySelector('#address').value='" + TestSite + "?" + n + "';document.querySelector('#addressForm').requestSubmit()");
                await WaitFor(() => current.Title.EndsWith("?" + n) && !current.Busy, "New tab " + n);
            }
            await MeasureSwitches("timings");
            await shell.CoreWebView2.CallDevToolsProtocolMethodAsync("Emulation.setCPUThrottlingRate", "{\"rate\":4}");
            await MeasureSwitches("throttled");
            await shell.CoreWebView2.CallDevToolsProtocolMethodAsync("Emulation.setCPUThrottlingRate", "{\"rate\":1}");
            await JS("document.querySelector('#tab1').click()");
            await WaitFor(() => current.Id == 1, "First tab");
            if (await current.Core.ExecuteScriptAsync("document.querySelector('input').value") != "\"kept\"") throw new Exception("Lost form state");
            await JS("document.querySelector('#tab1 button').click()");
            await AssertUI("state.tabs.length===7 && state.active===2");
            await JS("document.querySelector('[data-action=settings]').click()");
            await AssertUI("state.mode==='settings' && document.querySelector('#settings').getBoundingClientRect().top===document.querySelector('header').offsetHeight && document.querySelector('#home').hidden");
            await Picture("settings");
            await JS("document.querySelector('#choices [data-provider=duck]').click();document.querySelector('#done').click()");
            await AssertUI("state.mode==='web' && state.tabs.length===7");
            AddTab(null);
            await AssertUI("state.mode==='home' && state.tabs.length===8");
            await JS(@"document.querySelector('[data-theme=light]').click();
                document.querySelector('#openAppearance').click();
                document.querySelector('#motion').click();
                document.querySelector('#gradient').click()");
            await AssertUI("document.querySelector('#color2').hidden && !prefs.gradient");
            await JS(@"document.querySelector('#gradient').click();
                document.querySelector('#glass').click();
                for (const [id,c] of [['color1','#009977'],['color2','#7722ff']]) {
                    const picker=document.getElementById(id); picker.value=c; picker.dispatchEvent(new Event('input'));
                }");
            await AssertUI("document.documentElement.matches('.flat.light.still') && getComputedStyle(document.querySelector('#appearance')).backdropFilter==='none'");
            await Picture("custom");
            CloseTab(current);
            await AssertUI("state.mode==='web' && state.tabs.length===7");
            if (Environment.GetEnvironmentVariable("AILO_ONLINE") == "1")
            {
                foreach (string engine in new [] { "google", "duck" })
                {
                    await JS("apply({engine:'" + engine + "'});document.querySelector('#address').value='Chromium';document.querySelector('#addressForm').requestSubmit()");
                    string host = engine == "google" ? "www.google.com" : "duckduckgo.com";
                    await WaitFor(() => current.Url.Contains(host), "Search host " + host);
                    await WaitFor(() => !current.Busy, "Search load " + host, 45000);
                    await Task.Delay(1700);
                    Console.WriteLine(host + " | " + current.Title + " | " + await current.Core.ExecuteScriptAsync("[location.hostname,document.readyState,document.body?.innerText.slice(0,120),document.links.length]"));
                    using (var file = File.Create(".build/" + engine + ".png"))
                        await current.Core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, file);
                    if (await current.Core.ExecuteScriptAsync("location.hostname==='" + host + "' && document.links.length>10 && document.title.includes('Chromium')") != "true")
                        throw new Exception("Search results unavailable " + host);
                }
            }
            Close();
        }
        private async Task MeasureSwitches(string report)
        {
            var times = new long[24];
            for (int i = 0; i < times.Length; i++)
            {
                int id = i % 8 + 1;
                var clock = Stopwatch.StartNew();
                await JS("document.querySelector('#tab" + id + "').click()");
                await AssertUI("state.active===" + id + " && document.querySelector('#tab" + id + "').classList.contains('active')");
                if (current.Id != id || !current.View.Visible || tabs.Count(t => t.View.Visible) != 1)
                    throw new Exception("Visibility");
                if (await current.Core.ExecuteScriptAsync("document.readyState") != "\"complete\"") throw new Exception("Page unresponsive");
                times[i] = clock.ElapsedMilliseconds;
            }
            Array.Sort(times);
            string stats = "8 tabs, 24 switches (ms): median " + times[12] + ", max " + times.Last();
            Console.WriteLine(stats);
            File.WriteAllText(".build/" + report + ".txt",stats);
            if (times[12] > 250 || times.Last() > 1000) throw new Exception("Switch delay");
        }
    }
}
