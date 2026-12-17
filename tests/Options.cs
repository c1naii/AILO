using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace Ailo
{
    internal sealed partial class Browser
    {
        private Task<string> WatchStartup(CoreWebView2 core)
        {
            return core.AddScriptToExecuteOnDocumentCreatedAsync(@"window.startFrames=[];
                addEventListener('DOMContentLoaded', () => requestAnimationFrame(function tick(t) {
                    if (!document.querySelector('#home').classList.contains('starting')) startFrames.push(t);
                    if (startFrames.length===0 || t-startFrames[0]<650) requestAnimationFrame(tick);
                }));");
        }

        private void Press(Keys keys)
        {
            var e = new KeyEventArgs(keys);
            Shortcut(this, e);
            if (!e.Handled) throw new Exception("Unhandled shortcut " + keys);
        }

        private async Task CheckOptions()
        {
            await WaitFor(() => current.Core != null && !current.Busy, "Site ready");
            var core = current.Core;
            if (!core.IsMuted || Math.Abs(current.View.ZoomFactor - 1.25) > 0.001 ||
                core.Settings.IsStatusBarEnabled || core.Settings.IsSwipeNavigationEnabled ||
                core.Profile.IsGeneralAutofillEnabled || !core.Profile.IsPasswordAutosaveEnabled ||
                core.Profile.PreferredTrackingPreventionLevel != CoreWebView2TrackingPreventionLevel.Strict ||
                core.Profile.PreferredColorScheme != CoreWebView2PreferredColorScheme.Dark)
                throw new Exception("Web preferences mismatch: " + current.View.ZoomFactor);
        }

        private async Task OptionsTest()
        {
            if (Environment.GetEnvironmentVariable("AILO_TEST_PHASE") == "options-restart")
            {
                await AssertUI("state.tabs.length===2 && state.address.endsWith('?second') && prefs.restore && prefs.wallpaper==='pearl'");
                if (tabs.Count(t => t.View != null) != 1) throw new Exception("Expected deferred tab");
                await CheckOptions();
                Press(Keys.Control | Keys.Tab);
                await AssertUI("state.address.endsWith('fixture.html')");
                await CheckOptions();
                await JS("apply(defaults)");
                await AssertUI("!localStorage.getItem('session') && !prefs.restore");
                await WaitFor(() => !current.Core.IsMuted && current.View.ZoomFactor == 1, "Reset");
                return;
            }

            await AssertUI("document.title==='AILO' && !document.querySelector('#home').innerText.includes('Cinailo Corp') && document.querySelector('#settings').textContent.includes('by Cinailo Corp')");
            if (Text != "AILO") throw new Exception("Window title");
            await AssertUI("document.querySelectorAll('[id]').length===new Set([...document.querySelectorAll('[id]')].map(e=>e.id)).size");
            await AssertUI("startFrames.length>1 && startFrames.at(-1)-startFrames[0]>=650");
            Console.WriteLine("Startup ms: " + await JS("startFrames.map(t=>Math.round(t-startFrames[0]))"));
            await AssertUI("document.activeElement.id==='query'");
            await JS("document.querySelector('#query').blur()");
            await Task.Delay(520);
            await JS(@"window.frameProbe=[];
                const form=document.querySelector('#searchForm');
                document.querySelector('#query').focus();
                function sample(time) {
                    window.frameProbe.push([time,form.getBoundingClientRect().width]);
                    if (time-window.frameProbe[0][0]<500) requestAnimationFrame(sample);
                }
                requestAnimationFrame(sample)");
            await AssertUI("frameProbe.length > 1 && frameProbe.at(-1)[0]-frameProbe[0][0]>=500");
            await AssertUI("new Set(frameProbe.map(frame=>frame[1])).size>=4 && frameProbe.at(-1)[1]>frameProbe[0][1]");
            var motion = await JS(@"({frames:frameProbe.length,elapsedMs:Math.round(frameProbe.at(-1)[0]-frameProbe[0][0]),
                maxGapMs:Math.round(Math.max(...frameProbe.slice(1).map((f,i)=>f[0]-frameProbe[i][0])))})");
            Console.WriteLine(motion);
            System.IO.File.WriteAllText(".build/motion.json", motion);
            await JS("apply({motion:false});document.querySelector('#query').blur()");
            await AssertUI("getComputedStyle(document.querySelector('#searchForm')).transitionDuration==='0s' && document.getAnimations().length===0");
            await JS("apply({motion:true})");
            await CheckCustomization();
            await CheckAppearance();
            await JS("document.querySelector('[data-action=settings]').click()");
            await AssertUI("state.mode==='settings'");
            await JS("[...document.querySelectorAll('#categories button')].find(b=>b.textContent==='Игровой режим').click()");
            await Picture("gaming040");
            await JS(@"const filterBox=document.querySelector('#filter');
                filterBox.value='Масштаб'; filterBox.dispatchEvent(new Event('input'))");
            await AssertUI("document.querySelectorAll('article:not([hidden])').length===1 && document.querySelector('#zoom').offsetWidth>0");
            await Picture("filter");
            await JS(@"filterBox.value='';filterBox.dispatchEvent(new Event('input'));
                for (const id of ['restore','muted','gestures','statusBar','autofill','passwords','blockNotifications','blockLocation','blockMedia']) document.getElementById(id).click();
                for (const [id,val] of [['zoom','125'],['tracking','strict'],['siteTheme','dark']]) {
                    const el=document.getElementById(id); el.value=val; el.dispatchEvent(new Event('change'));
                }
                [...document.querySelectorAll('#categories button')].find(b=>b.textContent==='Конфиденциальность').click()");
            await AssertUI("prefs.zoom===125 && prefs.wallpaper==='pearl' && prefs.compact && document.querySelector('#timepiece').hidden");
            await Picture("privacy");
            await AssertUI("document.querySelector('#tracking').getBoundingClientRect().top>document.querySelector('.heading').getBoundingClientRect().bottom");
            await JS("document.querySelector('#done').click()");
            await AssertUI("state.mode==='home' && document.querySelector('h1').hidden && document.querySelector('header').offsetHeight<90");
            await Picture("minimal");
            await JS(@"const inputBox=document.querySelector('#query');
                inputBox.focus(); inputBox.value='git';inputBox.dispatchEvent(new Event('input'))");
            await AssertUI("!document.querySelector('#matches').hidden && document.querySelector('#matches span').textContent==='GitHub'");
            await JS("inputBox.dispatchEvent(new KeyboardEvent('keydown',{key:'ArrowDown'}))");
            await AssertUI("document.querySelector('#matches .selected span').textContent==='GitHub'");
            await JS("apply({suggest:false,onlineSuggest:false}); inputBox.dispatchEvent(new Event('input'))");
            await AssertUI("document.querySelector('#matches').hidden");
            await JS("apply({suggest:true});inputBox.value='" + TestSite + "';document.querySelector('#searchForm').requestSubmit()");
            await AssertUI("state.mode==='web'");
            await CheckOptions();
            await JS("apply({scripts:false})");
            await WaitFor(() => !current.Core.Settings.IsScriptEnabled, "Script setting");
            await JS("apply({scripts:true})");
            await WaitFor(() => current.Core.Settings.IsScriptEnabled, "Enable scripts");

            Press(Keys.Control | Keys.K);
            await AssertUI("document.querySelector('#commands').open");
            await Picture("commands");
            await JS(@"const findBox=document.querySelector('#find');
                findBox.value='Дублировать';findBox.dispatchEvent(new Event('input'));
                findBox.dispatchEvent(new KeyboardEvent('keydown',{key:'Enter'}))");
            await AssertUI("state.tabs.length===2 && !document.querySelector('#commands').open");
            await CheckOptions();
            Press(Keys.Control | Keys.W);
            await AssertUI("state.tabs.length===1 && state.canReopen");
            Press(Keys.Control | Keys.Shift | Keys.T);
            await AssertUI("state.tabs.length===2 && state.mode==='web' && !state.canReopen");
            await CheckOptions();
            await JS("document.querySelector('#address').value='" + TestSite + "?second'; document.querySelector('#addressForm').requestSubmit()");
            await AssertUI("state.address.endsWith('?second') && !state.busy && JSON.parse(localStorage.getItem('session')).urls.length===2");
            Press(Keys.Control | Keys.D);
            await AssertUI("document.querySelector('#pin').classList.contains('saved')");
        }

        private async Task CheckAppearance()
        {
            await AssertUI("document.querySelector('#widgetTools').hidden && !document.querySelector('#home [data-action=settings], #cycle, #settings [data-theme], #settings #walls, #settings #widgetOptions')");
            await Picture("home042");
            await JS("document.querySelector('#openAppearance').click()");
            await AssertUI("document.querySelector('#appearance').matches(':popover-open') && document.activeElement.id==='closeAppearance'");
            await Picture("appearance042");
            await JS("document.querySelector('#walls [data-wall=pearl]').click(); document.querySelector('[data-theme=light]').click()");
            await AssertUI("document.querySelector('#wall').dataset.wall==='pearl' && document.documentElement.matches('.light')");
            var wide = Size;
            Size = MinimumSize;
            await Picture("narrow042");
            shell.ZoomFactor = 2;
            await Picture("small042");
            Console.WriteLine(await JS(@"(()=>{const p=document.querySelector('#appearance'), b=p.getBoundingClientRect();
                return {width:innerWidth,height:innerHeight,x:b.left,right:b.right,bottom:b.bottom,scroll:p.scrollWidth,cw:p.clientWidth,ch:p.clientHeight,sh:p.scrollHeight};
            })()"));
            await AssertUI(@"(()=>{
                const panel=document.querySelector('#appearance'), rect=panel.getBoundingClientRect();
                return rect.right<=innerWidth && rect.left>=0 && panel.scrollWidth<=panel.clientWidth && panel.scrollHeight>panel.clientHeight;
            })()");
            shell.ZoomFactor = 1;
            Size = wide;
            foreach (string type in new [] { "keyDown", "keyUp" })
                await shell.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent", json.Serialize(new { type, key="Escape", code="Escape", windowsVirtualKeyCode=27 }));
            await AssertUI("!document.querySelector('#appearance').matches(':popover-open')");
            await JS(@"apply({engine:'duck'}); document.querySelector('#openAppearance').click(); document.querySelector('#resetAppearance').click();
                document.querySelector('#walls [data-wall=pearl]').click();
                for (const id of ['showNames','showLogo','compact']) document.getElementById(id).click();
                document.querySelector('#closeAppearance').click()");
            await AssertUI("prefs.theme==='dark' && prefs.wallpaper==='pearl' && prefs.engine==='duck' && !document.querySelector('#appearance').matches(':popover-open')");
        }

        private async Task CheckCustomization()
        {
            await JS(@"apply({clock:true,clockStyle:'dial',timerWidget:true,notesWidget:true});
                document.querySelector('#gameToggle').click()");
            await AssertUI("prefs.game && document.documentElement.matches('.flat.still') && !document.querySelector('#clockDial').hidden");
            await WaitFor(() => preferences.game && idle.Interval == 2000, "Game mode host options");
            await Picture("widgets041");
            await JS(@"document.querySelector('#openTimer').click(); document.querySelector('#timerStart').click()");
            await AssertUI("document.querySelector('#timerPanel').open && document.querySelector('#timerStart').textContent==='Пауза'");
            await JS("document.querySelector('#timerStart').click(); apply({timerMode:'focus'})");
            await Picture("timer041");
            await AssertUI("document.querySelector('#timerOutput').textContent==='25:00' && document.querySelector('#timerLengthRow').hidden");
            await JS(@"apply({timerMode:'stopwatch'}); document.querySelector('#timerStart').click()");
            await AssertUI("document.querySelector('#timerOutput').textContent==='0:01'");
            await JS(@"document.querySelector('#timerReset').click(); document.querySelector('#timerPanel').close();
                document.querySelector('#openNotes').click();
                document.querySelector('#noteAdd').click();
                const note041=document.querySelector('#noteText');
                note041.value='AILO'; note041.dispatchEvent(new Event('input'));
                document.querySelector('#notePin').click();
                document.querySelector('#noteAdd').click();
                note041.value='Вторая заметка'; note041.dispatchEvent(new Event('input'));
                const noteSearch=document.querySelector('#noteSearch');
                noteSearch.value='AILO'; noteSearch.dispatchEvent(new Event('input'));
                document.querySelector('#noteList button').click();
                noteSearch.value=''; noteSearch.dispatchEvent(new Event('input'))");
            await AssertUI("JSON.parse(localStorage.getItem('notes')).length===2 && document.querySelector('#noteText').value==='AILO' && document.querySelector('#notePin').getAttribute('aria-pressed')==='true'");
            await Picture("notes041");
            await JS("document.querySelector('#notesPanel').close(); apply(defaults)");
            if (Environment.GetEnvironmentVariable("AILO_VERIFY_SUGGEST") == "1")
            {
                foreach (string field in new [] { "query", "address" })
                {
                    await JS("apply({engine:'" + (field == "query" ? "google" : "duck") + "'});" +
                        "(()=>{const input=document.getElementById('" + field + "'); input.focus(); input.value='chromium'; input.dispatchEvent(new Event('input'));})()");
                    string list = field == "query" ? "#matches" : "#addressMatches";
                    await AssertUI("document.querySelectorAll('" + list + " [role=option]').length>=2", 220);
                    await AssertUI("getComputedStyle(document.querySelector('" + list + "')).overflow==='hidden'");
                    await Picture(field + "041");
                    await JS("(()=>{const input=document.getElementById('" + field + "'); input.dispatchEvent(new Event('input'));})()");
                    await AssertUI("document.querySelectorAll('" + list + " [role=option]').length>=2 && picks.get(document.activeElement).request===0");
                }
                await JS(@"document.querySelector('#address').blur(); document.querySelector('#query').value=''; apply(defaults)");
            }
        }
    }
}
