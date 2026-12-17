using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Web.Script.Serialization;

namespace Ailo
{
    internal static class UpdateTests
    {
        private static void Require(bool value, string name)
        {
            if (!value) throw new Exception(name);
        }

        public static int Main(string[] args)
        {
            string root = args[0];
            string fixture = args[1];
            string hash;
            using (var stream = File.OpenRead(fixture))
            using (var sha = SHA256.Create())
                hash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
            long size = new FileInfo(fixture).Length;
            var version = new Version("12.34.56");
            var asset = new UpdateRelease.Asset { name=UpdateRelease.AssetName, state="uploaded", size=size,
                digest="sha256:"+hash, browser_download_url="https://github.com/"+UpdateRelease.Repository+
                    "/releases/download/v"+version+"/"+UpdateRelease.AssetName };
            var release = new UpdateRelease.Release { tag_name="v"+version, assets=new[] {asset} };
            var json = new JavaScriptSerializer();
            var update = UpdateRelease.Parse(json.Serialize(release),new Version("1.0.0"));
            Require(update.Version == version && update.Hash == hash,"valid newer release");
            Require(UpdateRelease.Parse(json.Serialize(release),version) == null,"same version");
            Require(UpdateRelease.Parse(json.Serialize(release),new Version("14.0.0")) == null,"downgrade");
            release.prerelease = true;
            Require(UpdateRelease.Parse(json.Serialize(release),new Version("1.0.0")) == null,"prerelease");
            release.prerelease = false;
            release.draft = true;
            Require(UpdateRelease.Parse(json.Serialize(release),new Version("1.0.0")) == null,"draft release");
            release.draft = false;
            asset.browser_download_url = "https://example.test/AILO-Setup-x64.exe";
            bool rejected = false;
            try { UpdateRelease.Parse(json.Serialize(release),new Version("1.0.0")); }
            catch (InvalidDataException) { rejected=true; }
            Require(rejected,"foreign installer URL");
            Require(!UpdateRelease.SafeAssetRedirect(new Uri("http://release-assets.githubusercontent.com/file")),"insecure redirect");
            Require(!UpdateRelease.SafeAssetRedirect(new Uri("https://release-assets.githubusercontent.com.example.test/file")),"foreign redirect");
            Require(UpdateRelease.SafeAssetRedirect(new Uri("https://release-assets.githubusercontent.com/file")),"GitHub asset redirect");

            string dir = Path.Combine(root,version.ToString(3));
            Directory.CreateDirectory(dir);
            var installer = Path.Combine(dir,UpdateRelease.AssetName);
            File.Copy(fixture,installer,true);
            Require(UpdateRelease.VerifyInstaller(installer,version,hash,size),"verify installer identity");
            Require(!UpdateRelease.VerifyInstaller(installer,version,new string('0',64),size),"incorrect digest");
            Require(!UpdateRelease.VerifyInstaller(installer,new Version("12.34.57"),hash,size),"incorrect file version");
            File.AppendAllText(installer,"altered");
            Require(!UpdateRelease.VerifyInstaller(installer,version,hash,size),"tampered bytes");
            File.Copy(fixture,installer,true);
            string marker = Path.Combine(dir,"update-test-marker.txt");
            string mutex = UpdateRelease.RunningMutex + ".Test." + Guid.NewGuid().ToString("N");
            using (var another = new Mutex(false,mutex))
                Require(UpdateWorker.Install(root,Int32.MaxValue,version,hash,size,mutex)==2 && !File.Exists(marker),"browser still running");
            Require(UpdateWorker.Install(root,Int32.MaxValue,version,new string('0',64),size,mutex)==3 && !File.Exists(marker),"tampered installer never starts");

            using (var parent = Process.Start(new ProcessStartInfo("powershell.exe","-NoProfile -Command Start-Sleep -Milliseconds 900")
            { UseShellExecute=false,CreateNoWindow=true }))
            {
                var installation = System.Threading.Tasks.Task.Run(()=>UpdateWorker.Install(root,parent.Id,version,hash,size,mutex));
                Thread.Sleep(125);
                Require(!parent.HasExited && !File.Exists(marker),"wait for original process");
                Require(installation.Result == 0 && File.Exists(marker) && !File.Exists(installer),"install after closure");
            }
            Console.WriteLine("AILO update checks passed");
            return 0;
        }
    }
}
