using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Ailo
{
    internal sealed partial class Browser
    {
        private async Task LibraryTest(bool restart)
        {
            await AssertUI("state.mode==='home'");
            if (restart)
            {
                await AssertUI("prefs.wallpaper.startsWith('custom-') && getComputedStyle(document.querySelector('#wall')).backgroundImage.includes('blob:')");
                Press(Keys.Control | Keys.H);
                await AssertUI("state.mode==='history' && document.querySelector('#libraryItems').textContent.includes('library-test')");
                Press(Keys.Control | Keys.Shift | Keys.O);
                await AssertUI("state.mode==='bookmarks' && document.querySelector('#libraryItems').textContent.includes('library-test')");
                Press(Keys.Control | Keys.J);
                await AssertUI("state.mode==='downloads' && document.querySelector('#libraryItems').textContent.includes('Готово')");
                if (!File.Exists(downloads[0].path)) throw new Exception("Saved download missing");
                Press(Keys.Control | Keys.H);
                await AssertUI("state.mode==='history'");
                await JS(@"document.querySelector('#clearHistory').click();
                    document.querySelector('#clearPeriod').value='all';
                    document.querySelector('#clearHistoryForm').requestSubmit()");
                await AssertUI("JSON.parse(localStorage.getItem('visits')).length===0 && JSON.parse(localStorage.getItem('bookmarks')).length===1");
                return;
            }

            Activate();
            await Picture("home050");
            await JS("document.querySelector('#voiceSearch').click()");
            await AssertUI("document.querySelector('#voiceConsentDialog').open");
            await JS("document.querySelector('#voiceConsentDialog').close()");
            await AssertUI(@"(()=>{
                const q=document.querySelector('#query');
                const start=performance.now();
                q.value='ускорение поиска'; q.dispatchEvent(new Event('input'));
                window.inputLatency=performance.now()-start;
                return document.querySelector('#matches [role=option] span').textContent===q.value;
            })()");
            Console.WriteLine("Local search response ms: "+await JS("inputLatency"));
            await Picture("voice050");
            await JS(@"document.querySelector('#query').blur();
                document.querySelector('#openAppearance').click();
                fetch('pearl.png').then(r=>r.blob()).then(image=>personalWallpaper.use(new File([image],'wallpaper.png',{type:'image/png'})))");
            await AssertUI("prefs.wallpaper.startsWith('custom-') && !document.querySelector('#walls [data-wall^=custom]').hidden && getComputedStyle(document.querySelector('#wall')).backgroundImage.includes('blob:')");
            await Picture("wallpaper050");
            await JS("document.querySelector('#closeAppearance').click()");
            Navigate(current, TestSite+"?library-test");
            await WaitFor(() => current.Core != null && !current.Busy, "Library fixture");
            await AssertUI("JSON.parse(localStorage.getItem('visits')).some(v=>v.url.endsWith('library-test'))");
            var site = current;
            FindInPage(site.Core,"Next");
            await WaitFor(() => site.Core.Find.MatchCount >= 1,"Find text on page");
            site.Core.Find.Stop();
            Press(Keys.Control | Keys.Shift | Keys.D);
            await AssertUI("JSON.parse(localStorage.getItem('bookmarks')).length===1");
            await current.Core.ExecuteScriptAsync("document.querySelector('#downloadFixture').click()");
            await WaitFor(() => downloads.Any(x=>x.state=="done"),"Download completion",15000);
            if (!File.ReadAllText(downloads[0].path).Contains("AILO test download")) throw new Exception("Incorrect download bytes");
            Press(Keys.Control | Keys.J);
            await AssertUI("state.mode==='downloads' && document.querySelector('#libraryItems').textContent.includes('fixture-download.txt') && document.querySelector('#libraryItems').textContent.includes('Готово')");
            var libraryTab = current.Id;
            int count = tabs.Count;
            await Picture("downloads050");
            await JS("document.querySelector('.libraryNav [data-action=bookmarks]').click()");
            await AssertUI("state.mode==='bookmarks' && document.querySelector('#libraryItems').textContent.includes('library-test')");
            await Picture("bookmarks050");
            await JS("document.querySelector('.libraryNav [data-action=history]').click()");
            await AssertUI("state.mode==='history' && document.querySelector('#libraryItems').textContent.includes('library-test')");
            if (current.Id != libraryTab || tabs.Count != count) throw new Exception("Library sections created extra tabs");
            await Picture("history050");
            if (site.View == null) throw new Exception("Library disposed the website");
        }
    }
}
