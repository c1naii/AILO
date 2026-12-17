using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace Ailo
{
    internal sealed partial class Browser
    {
        private static CoreWebView2EnvironmentOptions CreateSyntheticMicrophone(string root)
        {
            string language = Environment.GetEnvironmentVariable("AILO_TEST_PHASE") == "privacy-english" ? "english" : "russian";
            string wav = Path.Combine(root,"synthetic-"+language+".wav");
            return new CoreWebView2EnvironmentOptions("--use-fake-device-for-media-stream --use-file-for-fake-audio-capture=\"" + wav + "\"");
        }

        private async Task PrivacyTest(bool restart)
        {
            await AssertUI("state.mode==='home'");
            if (Environment.GetEnvironmentVariable("AILO_TEST_PHASE") == "privacy-english")
            {
                await AssertUI("prefs.voiceConsent==='allow' && prefs.voiceDevice !== null && prefs.voiceLanguage==='ru'");
                ActionFor("settings");
                await AssertUI("state.mode==='settings'");
                await JS("document.querySelector('#manageVoiceDevice').click()");
                await AssertUI("document.querySelector('#voiceDeviceDialog').open && !document.querySelector('#voiceDeviceSave').disabled",180);
                await Picture("voiceDevices052");
                await JS(@"document.querySelector('#voiceDeviceSelect').value='';
                    document.querySelector('#voiceLanguageSelect').value='en';
                    document.querySelector('#voiceDeviceSave').click()");
                await AssertUI("prefs.voiceLanguage==='en' && !document.querySelector('#voiceDeviceDialog').open");
                Navigate(current, TestSite+"?dictate");
                await WaitFor(()=>current.Core != null && !current.Busy,"Address dictation fixture");
                var tab = current;
                await JS("document.querySelector('#voiceAddress').click()");
                await AssertUI("document.querySelector('#voiceAddress').matches('.recording') && !document.querySelector('#voiceConsentDialog').open",180);
                await Task.Delay(2600);
                await JS("document.querySelector('#voiceAddress').click()");
                await AssertUI("document.activeElement.id==='address' && document.querySelector('#address').value.toLowerCase().includes('weather')",350);
                if (current != tab || !current.Url.EndsWith("?dictate")) throw new Exception("Dictation must not navigate");
                AddTab(null);
                await AssertUI("state.mode==='home'");
                await JS("document.querySelector('#voiceAddress').click()");
                await AssertUI("document.querySelector('#voiceAddress').matches('.recording')",180);
                await Picture("voiceAddress052");
                await JS("apply({voiceConsent:'deny'}); document.querySelector('#voiceAddress').click()");
                await AssertUI("document.querySelector('#addressVoiceStatus').textContent.includes('запрещён')");
                await JS("apply({voiceConsent:'allow',voiceDevice:'missing-microphone'}); document.querySelector('#voiceAddress').click()");
                await AssertUI("document.querySelector('#addressVoiceStatus').textContent.includes('недоступен')",180);
                Console.WriteLine("Local English address dictation verified");
                return;
            }
            if (Environment.GetEnvironmentVariable("AILO_TEST_PHASE") == "privacy-legacy")
            {
                await AssertUI("prefs.wallpaper==='custom' && document.querySelector('#walls [data-wall=custom]') && getComputedStyle(document.querySelector('#wall')).backgroundImage.includes('blob:')");
                return;
            }
            if (restart)
            {
                await AssertUI(@"document.querySelector('#walls [aria-label=""Зимний фон""]') && prefs.wallpaper.startsWith('custom-') &&
                    document.querySelectorAll('#walls [data-wall^=custom]').length===1");
                if (!sitePermissions.Any(p=>p.kind=="microphone" && p.allowed) || !sitePermissions.Any(p=>p.kind=="location" && !p.allowed))
                    throw new Exception("Site decisions not persisted");
                await JS(@"fetch('pearl.png').then(r=>r.blob()).then(blob=>{
                    const open=indexedDB.open('ailo-wallpaper',1);
                    open.onsuccess=()=>{
                        const tx=open.result.transaction('images','readwrite');
                        tx.objectStore('images').put(blob,'current');
                        tx.oncomplete=()=>apply({wallpaper:'custom'});
                    };
                })");
                await AssertUI("prefs.wallpaper==='custom'");
                return;
            }

            Activate();
            await Picture("home051");
            await AssertUI("!document.querySelector('#searchForm [data-action=commands]')");
            await JS("document.querySelector('#voiceSearch').click()");
            await AssertUI("document.querySelector('#voiceConsentDialog').open && prefs.voiceConsent==='ask'");
            await Picture("voiceConsent051");
            await JS("document.querySelector('#voiceDeny').click()");
            await AssertUI("prefs.voiceConsent==='deny' && !document.querySelector('#voiceSearch').matches('.recording')");
            await JS("apply({voiceConsent:'ask'}); document.querySelector('#voiceSearch').click(); document.querySelector('#voiceAllow').click()");
            await AssertUI("document.querySelector('#voiceDeviceDialog').open && !document.querySelector('#voiceDeviceSave').disabled && document.querySelector('#voiceDeviceSelect').options.length>1",180);
            await JS("document.querySelector('#voiceDeviceSelect').selectedIndex=1; document.querySelector('#voiceDeviceSave').click()");
            await AssertUI("document.querySelector('#voiceSearch').matches('.recording')",180);
            await Picture("voiceRecording051");
            await Task.Delay(2600);
            await JS("document.querySelector('#voiceSearch').click()");
            await AssertUI("document.querySelector('#query').value.toLowerCase().includes('погод')",350);
            Console.WriteLine("Local Russian recognition verified");
            await JS(@"document.querySelector('#query').blur(); document.querySelector('#openAppearance').click();
                fetch('pearl.png').then(r=>r.blob()).then(async blob=>{
                    const record = await personalWallpaper.use(new File([blob],'Новый фон.png',{type:'image/png'}));
                    await personalWallpaper.use(new File([blob],'Лишний фон.png',{type:'image/png'}));
                    apply({wallpaper:record});
                })");
            await AssertUI("document.querySelectorAll('#walls [data-wall^=custom]').length===2");
            await JS(@"(()=>{
                const tile=document.querySelector('#walls [aria-label=""Новый фон""]');
                const r=tile.getBoundingClientRect();
                tile.dispatchEvent(new MouseEvent('contextmenu',{bubbles:true,cancelable:true,clientX:r.left+12,clientY:r.top+15}));
            })()");
            await AssertUI("document.querySelector('#wallContext').matches(':popover-open')");
            await Picture("wallMenu051");
            await JS("document.querySelector('#renameWallpaper').click()");
            await AssertUI("document.querySelector('#appearance').matches(':popover-open') && document.activeElement.matches('.wallRenameInline input') && !document.querySelector('dialog[open]')");
            await Picture("rename052");
            await JS(@"document.querySelector('.wallRenameInline input').value='Зимний фон';
                document.querySelector('.wallRenameInline').requestSubmit()");
            await AssertUI(@"document.querySelector('#walls [aria-label=""Зимний фон""]') && document.querySelector('#appearance').matches(':popover-open')");
            await JS(@"document.querySelector('#walls [aria-label=""Лишний фон""]').dispatchEvent(new MouseEvent('contextmenu',{bubbles:true,cancelable:true}));
                document.querySelector('#deleteWallpaper').click();
                document.querySelector('#confirmWallRemove').click()");
            await AssertUI("document.querySelectorAll('#walls [data-wall^=custom]').length===1 && prefs.wallpaper.startsWith('custom-')");
            await JS(@"document.querySelector('#walls [data-wall=aurora]').dispatchEvent(new MouseEvent('contextmenu',{bubbles:true,cancelable:true}))");
            await AssertUI("!document.querySelector('#wallContext').matches(':popover-open')");
            Navigate(current,TestSite+"?permissions");
            await WaitFor(()=>current.Core != null && !current.Busy,"Permissions fixture");
            await current.Core.ExecuteScriptAsync("window.testAudio='waiting'; navigator.mediaDevices.getUserMedia({audio:true}).then(s=>{window.testAudio='allowed';s.getTracks().forEach(t=>t.stop())},()=>window.testAudio='denied')");
            await WaitFor(()=>testPermissionPrompt!=null,"Website microphone prompt");
            testPermissionPrompt.Controls.OfType<Button>().First(b=>b.DialogResult==DialogResult.Yes).PerformClick();
            await WaitFor(()=>sitePermissions.Any(p=>p.kind=="microphone" && p.allowed),"Saved website microphone approval");
            await CheckPageValue("testAudio","\"allowed\"");
            await current.Core.ExecuteScriptAsync("window.testLocation='waiting'; navigator.geolocation.getCurrentPosition(()=>window.testLocation='allowed',e=>window.testLocation=e.code)");
            await WaitFor(()=>testPermissionPrompt!=null,"Website location prompt");
            testPermissionPrompt.Controls.OfType<Button>().First(b=>b.DialogResult==DialogResult.No).PerformClick();
            await WaitFor(()=>sitePermissions.Any(p=>p.kind=="location" && !p.allowed),"Saved website location denial");
            await CheckPageValue("testLocation","1");
            var location = sitePermissions.Find(p=>p.kind=="location");
            EditSitePermission(new Command { id=1,url=location.id });
            await current.Core.CallDevToolsProtocolMethodAsync("Emulation.setGeolocationOverride", "{\"latitude\":12.5,\"longitude\":24.5,\"accuracy\":5}");
            await current.Core.ExecuteScriptAsync("window.testLocation='waiting'; navigator.geolocation.getCurrentPosition(p=>window.testLocation=p.coords.latitude,e=>window.testLocation=e.code)");
            await CheckPageValue("testLocation","12.5");
            EditSitePermission(new Command { id=2,url=location.id });
            await JS("apply({blockMicrophone:true,blockLocation:true})");
            await WaitFor(()=>preferences.blockMicrophone && preferences.blockLocation,"Global block settings");
            await current.Core.ExecuteScriptAsync("window.testAudio='waiting'; navigator.mediaDevices.getUserMedia({audio:true}).then(s=>{window.testAudio='allowed';s.getTracks().forEach(t=>t.stop())},()=>window.testAudio='denied')");
            await CheckPageValue("testAudio","\"denied\"");
            await JS("apply({blockMicrophone:false,blockLocation:false})");
            ActionFor("settings");
            await AssertUI("state.mode==='settings'");
            await JS("[...document.querySelectorAll('#categories button')].find(b=>b.textContent==='Конфиденциальность').click(); document.querySelector('#managePermissions').click()");
            await AssertUI("document.querySelectorAll('#permissionItems select').length===2");
            await Picture("permissions051");
        }

        private async Task CheckPageValue(string name,string expected)
        {
            for (int i=0;i<85;i++)
            {
                if (await current.Core.ExecuteScriptAsync("window."+name) == expected) return;
                await Task.Delay(40);
            }
            throw new Exception("Expected " + name + " = " + expected + ", got " + await current.Core.ExecuteScriptAsync("window."+name));
        }
    }
}
