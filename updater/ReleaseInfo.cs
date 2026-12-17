using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Ailo
{
    internal static class UpdateRelease
    {
        internal const string Repository = "c1naii/AILO";
        internal const string AssetName = "AILO-Setup-x64.exe";
        internal const string ReleasePage = "https://github.com/" + Repository + "/releases/latest";
        internal const string Api = "https://api.github.com/repos/" + Repository + "/releases/latest";
        internal const string RunningMutex = @"Local\Cinailo.AILO.9d26c5f9.Running";
        internal const long MaxInstallerBytes = 350L * 1024 * 1024;

        public sealed class Release
        {
            public string tag_name { get; set; }
            public bool draft { get; set; }
            public bool prerelease { get; set; }
            public Asset[] assets { get; set; }
        }

        public sealed class Asset
        {
            public string name { get; set; }
            public string state { get; set; }
            public long size { get; set; }
            public string digest { get; set; }
            public string browser_download_url { get; set; }
        }

        internal sealed class Candidate
        {
            public Version Version;
            public Uri Uri;
            public long Size;
            public string Hash;
        }

        internal static Version StableVersion(string text)
        {
            Version version;
            if (String.IsNullOrEmpty(text) || !Regex.IsMatch(text, @"^\d{1,5}\.\d{1,5}\.\d{1,5}$") ||
                !Version.TryParse(text,out version) || version.ToString(3) != text) return null;
            return version;
        }

        internal static Candidate Parse(string metadata, Version current)
        {
            var release = new JavaScriptSerializer().Deserialize<Release>(metadata);
            if (release == null || release.draft || release.prerelease || String.IsNullOrEmpty(release.tag_name) ||
                !release.tag_name.StartsWith("v",StringComparison.Ordinal)) return null;
            var version = StableVersion(release.tag_name.Substring(1));
            if (version == null || version <= current) return null;
            var asset = (release.assets ?? new Asset[0]).FirstOrDefault(a=>a != null && a.name == AssetName);
            string expected = "https://github.com/" + Repository + "/releases/download/" + release.tag_name + "/" + AssetName;
            if (asset == null || asset.state != "uploaded" || asset.browser_download_url != expected ||
                asset.size <= 0 || asset.size > MaxInstallerBytes || String.IsNullOrEmpty(asset.digest) ||
                !asset.digest.StartsWith("sha256:",StringComparison.Ordinal) || !ValidHash(asset.digest.Substring(7)))
                throw new InvalidDataException("Release installer metadata is invalid.");
            return new Candidate { Version=version, Uri=new Uri(expected), Size=asset.size, Hash=asset.digest.Substring(7) };
        }

        internal static bool ValidHash(string hash)
        {
            return hash != null && Regex.IsMatch(hash,@"\A[0-9a-fA-F]{64}\z");
        }

        internal static bool SafeAssetRedirect(Uri uri)
        {
            return uri != null && uri.IsAbsoluteUri && uri.Scheme == "https" && uri.IsDefaultPort && uri.UserInfo.Length == 0 &&
                (uri.Host == "release-assets.githubusercontent.com" || uri.Host == "objects.githubusercontent.com" ||
                 uri.Host == "github-releases.githubusercontent.com");
        }

        internal static string CacheRoot()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Cinailo","AILO","Updates");
        }

        internal static bool VerifyInstaller(string path, Version version, string hash, long size)
        {
            if (!ValidHash(hash) || version == null || !File.Exists(path)) return false;
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create())
            {
                if (stream.Length != size || size <= 0 || size > MaxInstallerBytes) return false;
                string actual = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
                if (!String.Equals(actual,hash,StringComparison.OrdinalIgnoreCase)) return false;
                var file = FileVersionInfo.GetVersionInfo(path);
                return file.FileMajorPart == version.Major && file.FileMinorPart == version.Minor &&
                    file.FileBuildPart == version.Build && (file.CompanyName ?? "").Trim() == "Cinailo Corp" &&
                    (file.ProductName ?? "").Trim() == "AILO";
            }
        }
    }
}
