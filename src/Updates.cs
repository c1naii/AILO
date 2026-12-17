using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Ailo
{
    internal sealed partial class Browser
    {
        private readonly HttpClient updateClient = new HttpClient(new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        }) { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 262144 };
        private readonly System.Windows.Forms.Timer updateTimer = new System.Windows.Forms.Timer { Interval = 4*60*60*1000 };
        private readonly CancellationTokenSource updateLifetime = new CancellationTokenSource();
        private UpdateRelease.Candidate preparedUpdate;
        private bool checkingUpdate, updateInstalledBuild, updateStartup;
        private bool InstallUpdates { get { return preferences != null && preferences.autoUpdate; } }

        private void InitializeUpdates()
        {
            updateInstalledBuild = IsRegisteredInstall();
            updateClient.DefaultRequestHeaders.UserAgent.ParseAdd("AILO-Updater");
            updateTimer.Tick += (s,e) => CheckUpdate(false);
            FormClosed += (s,e) => {
                if (e.CloseReason == CloseReason.UserClosing && activeDownloads.Count == 0) StartPreparedUpdate();
                updateTimer.Dispose();
                updateLifetime.Cancel();
                updateClient.Dispose();
                updateLifetime.Dispose();
            };
        }

        private static bool IsRegisteredInstall()
        {
#if SMOKE
            return false;
#else
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{FC4C64A7-BF5B-4883-9734-241959264733}_is1"))
            {
                var location = key == null ? null : key.GetValue("InstallLocation") as string;
                return !String.IsNullOrEmpty(location) && String.Equals(location.TrimEnd('\\'), Application.StartupPath.TrimEnd('\\'),
                    StringComparison.OrdinalIgnoreCase);
            }
#endif
        }

        private async void ConfigureUpdates()
        {
            if (!ready || !updateInstalledBuild) return;
            if (!InstallUpdates)
            {
                updateTimer.Stop();
                return;
            }
            updateTimer.Start();
            if (updateStartup) return;
            updateStartup = true;
            await Task.Delay(2500);
            if (!IsDisposed && !Disposing && InstallUpdates) CheckUpdate(false);
        }

        private void PublishUpdate(string message)
        {
            if (ready && !IsDisposed && !Disposing)
                shell.CoreWebView2.PostWebMessageAsJson(json.Serialize(new { updateStatus = message }));
        }

        private async void CheckUpdate(bool manual)
        {
            if (!updateInstalledBuild)
            {
                if (manual) PublishUpdate("Автообновление работает в установленном AILO.");
                return;
            }
            if (!InstallUpdates)
            {
                if (manual) PublishUpdate("Включите автообновление, чтобы скачать новый выпуск.");
                return;
            }
            if (checkingUpdate) return;
            checkingUpdate = true;
            if (manual) PublishUpdate("Проверяем GitHub Releases…");
            try
            {
                var current = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
                using (var response = await updateClient.GetAsync(UpdateRelease.Api,updateLifetime.Token))
                {
                    response.EnsureSuccessStatusCode();
                    var update = UpdateRelease.Parse(await response.Content.ReadAsStringAsync(),new Version(current.ToString(3)));
                    if (update == null)
                    {
                        preparedUpdate = null;
                        if (manual) PublishUpdate("Установлена последняя стабильная версия.");
                        return;
                    }
                    if (!InstallUpdates || IsDisposed) return;
                    if (preparedUpdate != null && preparedUpdate.Hash != update.Hash) preparedUpdate = null;
                    PublishUpdate("Загружается AILO " + update.Version + "…");
                    await DownloadUpdate(update);
                    if (IsDisposed || Disposing) return;
                    preparedUpdate = update;
                    PublishUpdate("AILO " + update.Version + " готов. Установится после выхода из браузера.");
                }
            }
            catch (Exception error)
            {
                if (!IsDisposed && !Disposing) PublishUpdate("Не удалось проверить или загрузить обновление. Попробуйте позже.");
                Debug.WriteLine(error.Message);
            }
            finally { checkingUpdate = false; }
        }

        private async Task DownloadUpdate(UpdateRelease.Candidate update)
        {
            string folder = Path.Combine(UpdateRelease.CacheRoot(),update.Version.ToString(3));
            Directory.CreateDirectory(folder);
            string installer = Path.Combine(folder,UpdateRelease.AssetName);
            if (await Task.Run(()=>UpdateRelease.VerifyInstaller(installer,update.Version,update.Hash,update.Size))) return;
            string temporary = installer + ".part";
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(updateLifetime.Token))
            {
                timeout.CancelAfter(TimeSpan.FromMinutes(8));
                Uri location = update.Uri;
                try
                {
                    for (int redirect=0; redirect<3; redirect++)
                    {
                        using (var response = await updateClient.GetAsync(location,HttpCompletionOption.ResponseHeadersRead,timeout.Token))
                        {
                            if ((int)response.StatusCode >= 300 && (int)response.StatusCode < 400)
                            {
                                location = response.Headers.Location;
                                if (!UpdateRelease.SafeAssetRedirect(location)) throw new InvalidDataException("Unexpected release redirect.");
                                continue;
                            }
                            response.EnsureSuccessStatusCode();
                            long written = 0;
                            using (var input = await response.Content.ReadAsStreamAsync())
                            using (var output = new FileStream(temporary,FileMode.Create,FileAccess.Write,FileShare.None,65536,true))
                            {
                                var buffer = new byte[65536];
                                int count;
                                while ((count = await input.ReadAsync(buffer,0,buffer.Length,timeout.Token)) != 0)
                                {
                                    written += count;
                                    if (written > update.Size) throw new InvalidDataException("Release asset is too large.");
                                    await output.WriteAsync(buffer,0,count,timeout.Token);
                                }
                            }
                            if (written != update.Size || !await Task.Run(()=>UpdateRelease.VerifyInstaller(temporary,update.Version,update.Hash,update.Size)))
                                throw new InvalidDataException("Release asset failed verification.");
                            if (File.Exists(installer)) File.Replace(temporary,installer,null);
                            else File.Move(temporary,installer);
                            return;
                        }
                    }
                    throw new InvalidDataException("Too many release redirects.");
                }
                finally
                {
                    if (File.Exists(temporary))
                        try { File.Delete(temporary); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                }
            }
        }

        private void StartPreparedUpdate()
        {
            var update = preparedUpdate;
            if (!updateInstalledBuild || !InstallUpdates || update == null) return;
            try
            {
                string folder = Path.Combine(UpdateRelease.CacheRoot(),update.Version.ToString(3));
                string worker = Path.Combine(folder,"AILO.Update.exe");
                File.Copy(Path.Combine(Application.StartupPath,"AILO.Update.exe"),worker,true);
                using (var app = Process.GetCurrentProcess())
                using (Process.Start(new ProcessStartInfo(worker, app.Id+" "+update.Version.ToString(3)+" "+update.Hash+" "+update.Size)
                {
                    UseShellExecute=false, CreateNoWindow=true, WorkingDirectory=folder
                })) { }
            }
            catch (Exception error) { Debug.WriteLine(error.Message); }
        }
    }
}
