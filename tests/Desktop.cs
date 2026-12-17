using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace Ailo
{
    internal sealed partial class Browser
    {
        private async Task<Point> ButtonPoint(string selector)
        {
            string pos = await JS(@"(()=>{const b=document.querySelector(" + json.Serialize(selector) + @").getBoundingClientRect();
              return [Math.round(b.x+b.width/2),Math.round(b.y+b.height/2)]})()");
            var xy = json.Deserialize<int[]>(pos);
            return new Point(xy[0], xy[1]);
        }

        private async Task ClickTabButton(string selector = "[data-action=new]", string next = "[data-action=new]")
        {
            var point = await ButtonPoint(selector);
            var core = shell.CoreWebView2;
            int count = tabs.Count;
            foreach (string type in new [] { "mousePressed", "mouseReleased" })
                await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent", json.Serialize(new {type, x=point.X, y=point.Y, button="left",clickCount=1}));
            await WaitFor(() => tabs.Count == count + (selector == "[data-action=new]" ? 1 : -1), "Mouse tab button");
            await Task.Delay(150);
            var center = await ButtonPoint(next);
            var scale = json.Deserialize<double>(await JS("devicePixelRatio"));
            Point target = shell.PointToScreen(new Point((int)Math.Round(center.X * scale), (int)Math.Round(center.Y * scale)));
            if (Math.Abs(Cursor.Position.X - target.X) > 2 || Math.Abs(Cursor.Position.Y - target.Y) > 2)
                throw new Exception("Pointer " + Cursor.Position + " != " + target);
        }

        private async Task DesktopTest()
        {
            await AssertUI("!document.querySelector('#home').classList.contains('starting') && prefs.wallpaper==='aurora' && !prefs.clock && prefs.color1==='#d3d9e3' && prefs.color2==='#6a7892' && prefs.gradient && !document.querySelector('.brand')");
            await AssertUI("document.querySelectorAll('#walls button:not([hidden])').length===3 && document.querySelector('#timepiece').hidden && document.querySelector('#tabs img').naturalWidth===128");
            if (shell.Bounds != ClientRectangle) throw new Exception("Frame");
            var before = Bounds;
            ToggleSize();
            await Task.Delay(420);
            Console.WriteLine("Maximized " + ClientRectangle + " work " + Screen.FromHandle(Handle).WorkingArea);
            if (WindowState != FormWindowState.Maximized || ClientSize != Screen.FromHandle(Handle).WorkingArea.Size) throw new Exception("Maximized bounds");
            ToggleSize();
            await Task.Delay(420);
            Console.WriteLine("Initial " + before + ", restored " + Bounds);
            if (Bounds != before) throw new Exception("Changed bounds");
            var original = Cursor.Position;
            try
            {
                Activate();
                await ClickTabButton();
                await ClickTabButton();
                Point pos = Cursor.Position;
                Press(Keys.Control | Keys.T);
                await WaitFor(() => tabs.Count == 4, "Ctrl T");
                if (pos != Cursor.Position) throw new Exception("Moved pointer from keyboard");
                await Task.Delay(350);
                await ClickTabButton("#tab2 button", "#tab3 button");
                await ClickTabButton("#tab3 button", "#tab4 button");
                await ClickTabButton("#tab4 button", "#tab1 button");
                pos = Cursor.Position;
                for (int i=0;i<4;i++) AddTab(null);
                Press(Keys.Control | Keys.W);
                await WaitFor(() => tabs.Count == 4, "Ctrl W");
                await Task.Delay(200);
                if (pos != Cursor.Position) throw new Exception("Moved pointer from keyboard close");
            }
            finally { Cursor.Position = original; }

            for (int i=4; i<30; i++) AddTab(null);
            await AssertUI("state.tabs.length===30 && !document.querySelector('.tab.active').hidden");
            await JS(@"window.wholeTabs=()=>{
                const strip=document.querySelector('#tabs').getBoundingClientRect();
                const visible=[...document.querySelectorAll('.tab')].filter(t=>{
                    const b=t.getBoundingClientRect();
                    return b.left>=strip.left-0.5 && b.right<=strip.right+0.5;
                });
                return visible.length>=2 && visible.length<30 && !document.querySelector('#tabsLeft').hidden &&
                    visible.every(t=>t.getBoundingClientRect().width<202 && t.querySelector('button').getBoundingClientRect().right<t.getBoundingClientRect().right);
            }; window.tabInView=t=>{
                const strip=document.querySelector('#tabs').getBoundingClientRect(), box=t.getBoundingClientRect();
                return box.left>=strip.left-.5 && box.right<=strip.right+.5;
            }; apply({clock:true})");
            await Picture("manyTabs");
            await AssertUI("wholeTabs() && tabInView(document.querySelector('.tab:last-child')) && document.querySelectorAll('#tabs .tab:not([hidden])').length===30");
            await JS("document.querySelector('#tabs').dispatchEvent(new WheelEvent('wheel',{deltaY:-100}))");
            await AssertUI("wholeTabs() && !tabInView(document.querySelector('.tab:last-child')) && !document.querySelector('#tabsRight').disabled");
            Size = MinimumSize;
            await Picture("manySmall");
            await AssertUI("wholeTabs() && tabInView(document.querySelector('.tab.active'))");
            await AssertUI(@"(()=>{
                const box=id=>document.querySelector(id).getBoundingClientRect();
                return box('h1').bottom < box('#timepiece').top &&
                    box('#timepiece').bottom < box('#searchForm').top &&
                    Math.abs(box('#timeValue').top-box('#date').top)<8;
            })()");
            SelectTab(tabs[0]);
            await AssertUI("wholeTabs() && tabInView(document.querySelector('.tab:first-child')) && !document.querySelector('#tabsRight').disabled");
            await JS(@"(()=>{
                const last=[...document.querySelectorAll('.tab')].filter(tabInView).pop();
                last.focus();
                last.dispatchEvent(new KeyboardEvent('keydown',{key:'ArrowRight'}));
            })()");
            await AssertUI("wholeTabs() && document.activeElement.matches('.tab.active') && tabInView(document.activeElement)");
            SelectTab(tabs[0]);
            while (tabs.Count>4) CloseTab(tabs[tabs.Count-1]);
            Size = before.Size;
            await JS("apply({clock:false})");
            ActionFor("settings");
            await AssertUI("state.mode==='settings'");
            await JS("document.querySelector('#settings').scrollTop=99999");
            await Picture("bottom");
            await AssertUI(@"(()=>{const i=document.querySelector('.info').getBoundingClientRect(), k=document.querySelector('#shortcuts').getBoundingClientRect();
                return i.y>=k.bottom && i.bottom<=innerHeight && Math.abs(i.left+i.width/2-k.left-k.width/2)<2 &&
                  getComputedStyle(document.querySelector('#settings'),'::-webkit-scrollbar-thumb').borderRadius==='12px'})()");
            await JS("document.querySelector('#clock').click()");
            await AssertUI("prefs.clock && !document.querySelector('#timepiece').hidden");
            await JS("document.querySelector('#clock').click();document.querySelector('#settings').scrollTop=0;apply({motion:false})");
            await CheckSizes();
            await JS("apply(defaults);document.querySelector('#done').click()");
            await AssertUI("state.mode==='home'");
            if (ExternalPage("javascript:alert(1)") != null || ExternalPage(Path.GetFullPath("Build.cmd")) != null ||
                ExternalPage("http://example.org/") == null) throw new Exception("Protocol validation");
            OpenSecond(TestSite+"?external");
            await WaitFor(() => current.Title=="AILO test?external" && !current.Busy, "External URL");
            var first = current;
            string html = Path.GetFullPath("tests/fixture.html");
            OpenSecond(html);
            await WaitFor(() => current != first && current.Title=="AILO test" && !current.Busy, "External HTML");
            first.InactiveSince = DateTime.UtcNow.AddSeconds(-60);
            TrimInactive(null,EventArgs.Empty);
            if (!first.LowMemory) throw new Exception("Inactive memory");
            SelectTab(first);
            if (first.Core.MemoryUsageTargetLevel != CoreWebView2MemoryUsageTargetLevel.Normal) throw new Exception("Resume memory");
            var other = tabs.Find(t => t.Core != null && t != first);
            await JS("apply({game:true,gameMute:true})");
            await WaitFor(() => preferences.game && other.Core.IsMuted && !first.Core.IsMuted, "Game mode sound");
            if (other.LowMemory) SelectTab(other);
            SelectTab(first);
            other.InactiveSince = DateTime.UtcNow.AddSeconds(-7);
            TrimInactive(null,EventArgs.Empty);
            if (!other.LowMemory) throw new Exception("Game mode memory");
            await JS("apply({game:false})");
            await WaitFor(() => !other.Core.IsMuted && idle.Interval == 15000, "Game mode exit");
            if (!first.View.Visible) throw new Exception("Active site");
            AddTab(null);
            Navigate(current, TestSite+"?budget");
            await WaitFor(() => !current.Busy, "Budget fixture");
            var inactive = current;
            SelectTab(first);
            inactive.InactiveSince = DateTime.UtcNow.AddSeconds(-45);
            await JS("apply({game:true,cpuLimit:80,ramLimit:256})");
            await WaitFor(() => appliedCpu == 80, "Windows CPU job limit");
            await WaitFor(() => inactive.View == null && suspendedTabs >= 1, "Memory budget unloading", 12000);
            if (first.View == null || other.View == null) throw new Exception("Protected tabs unloaded");
            ActionFor("settings");
            await AssertUI("document.querySelector('#usageRam').textContent.endsWith('МБ') && document.querySelector('#usageCpu').textContent.endsWith('%')");
            await JS("[...document.querySelectorAll('#categories button')].find(b=>b.textContent==='Игровой режим').click()");
            await Picture("resources041");
            await JS("apply({game:false})");
            await WaitFor(() => appliedCpu == 0, "Remove Windows CPU job limit");
            SelectTab(inactive);
            await WaitFor(() => inactive.Core != null && !inactive.Busy && inactive.Core.Source.EndsWith("?budget"), "Restore unloaded tab");
        }

        private void OpenSecond(string arg)
        {
            Process.Start(new ProcessStartInfo(Application.ExecutablePath, "\""+arg+"\"") {UseShellExecute=false,CreateNoWindow=true});
        }

        private async Task CheckSizes()
        {
            var old = Size;
            foreach (string theme in new [] {"dark","light"})
            {
                await JS("apply({theme:'"+theme+"'})");
                foreach (int width in new [] {375,768,1280,1920})
                {
                    Size = new Size(width==375 ? 750 : width, width==375 ? 980 : 820);
                    shell.ZoomFactor = width==375 ? 2 : 1;
                    await Task.Delay(280);
                    var sizes = await JS(@"[innerWidth, document.querySelector('#settings').scrollWidth-document.querySelector('#settings').clientWidth, document.querySelector('nav').scrollWidth-innerWidth]");
                    Console.WriteLine(theme+" "+sizes);
                    await Picture(theme+width);
                    await AssertUI("document.querySelector('#settings').scrollWidth<=document.querySelector('#settings').clientWidth && document.querySelector('nav').scrollWidth<=innerWidth");
                }
            }
            Size=old;
            shell.ZoomFactor=1;
        }
    }
}
