using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace AMDHandheldDriverInstaller
{
    internal sealed class AppRelease
    {
        internal Version Version;
        internal Uri Download;
        internal long Size;
        internal string Sha256;
    }

    internal static class AppUpdater
    {
        const string ApiUrl = "https://api.github.com/repos/exploitz86/AMD-Handheld-Driver-Installer/releases/latest";
        const string DownloadPrefix = "https://github.com/exploitz86/AMD-Handheld-Driver-Installer/releases/download/";
        const string AssetName = "AMDHandheldDriverInstaller.exe";
        const long MaximumBytes = 50L * 1024 * 1024;
        const string StagePrefix = "AMDHandheldDriverInstaller-update-";
        const string HelperName = "helper.exe";
        const string DownloadName = "download.exe";

        static IDictionary<string, object> Object(object value)
        {
            IDictionary<string, object> result = value as IDictionary<string, object>;
            if (result == null) throw new InvalidDataException("Invalid GitHub release metadata.");
            return result;
        }

        static object Required(IDictionary<string, object> data, string key)
        {
            object value;
            if (!data.TryGetValue(key, out value) || value == null)
                throw new InvalidDataException("GitHub release metadata is missing " + key + ".");
            return value;
        }

        internal static AppRelease ParseRelease(string json)
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = 1024 * 1024;
            IDictionary<string, object> root = Object(serializer.DeserializeObject(json));
            if (!(Required(root, "draft") is bool) || (bool)root["draft"] ||
                !(Required(root, "prerelease") is bool) || (bool)root["prerelease"])
                throw new InvalidDataException("The GitHub release is not a published stable release.");
            string tag = Required(root, "tag_name") as string;
            Version version;
            if (tag == null || !Regex.IsMatch(tag, @"^v\d+\.\d+\.\d+\.\d+$") ||
                !Version.TryParse(tag.Substring(1), out version))
                throw new InvalidDataException("The release tag does not contain a four-part version.");
            object[] assets = Required(root, "assets") as object[];
            if (assets == null) throw new InvalidDataException("Invalid GitHub release assets.");
            AppRelease found = null;
            foreach (object item in assets)
            {
                IDictionary<string, object> asset = Object(item);
                if (!String.Equals(Required(asset, "name") as string, AssetName, StringComparison.Ordinal)) continue;
                if (found != null) throw new InvalidDataException("The release contains duplicate executable assets.");
                string url = Required(asset, "browser_download_url") as string;
                string digest = Required(asset, "digest") as string;
                long size;
                try { size = Convert.ToInt64(Required(asset, "size"), CultureInfo.InvariantCulture); }
                catch (Exception ex) { throw new InvalidDataException("Invalid release asset size.", ex); }
                if (!String.Equals(url, DownloadPrefix + tag + "/" + AssetName, StringComparison.Ordinal) ||
                    !String.Equals(Required(asset, "state") as string, "uploaded", StringComparison.Ordinal) ||
                    size <= 0 || size > MaximumBytes || digest == null ||
                    !Regex.IsMatch(digest, @"^sha256:[0-9a-fA-F]{64}$"))
                    throw new InvalidDataException("The release executable has invalid download metadata.");
                found = new AppRelease { Version = version, Download = new Uri(url), Size = size,
                    Sha256 = digest.Substring(7).ToLowerInvariant() };
            }
            if (found == null) throw new InvalidDataException("The release does not contain " + AssetName + ".");
            return found;
        }

        static HttpWebResponse Request(Uri uri)
        {
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(uri);
            request.AllowAutoRedirect = false;
            request.Timeout = 30000;
            request.ReadWriteTimeout = 60000;
            request.UserAgent = "AMDHandheldDriverInstaller-update";
            request.Accept = "application/vnd.github+json";
            return (HttpWebResponse)request.GetResponse();
        }

        internal static AppRelease Check()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            using (HttpWebResponse response = Request(new Uri(ApiUrl)))
            {
                if (response.StatusCode != HttpStatusCode.OK || response.ContentLength > 1024 * 1024)
                    throw new InvalidDataException("GitHub returned an invalid release response.");
                using (StreamReader reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                {
                    char[] buffer = new char[8192];
                    StringBuilder json = new StringBuilder();
                    int count;
                    while ((count = reader.Read(buffer, 0, buffer.Length)) != 0)
                    {
                        if (json.Length + count > 1024 * 1024) throw new InvalidDataException("GitHub release response is too large.");
                        json.Append(buffer, 0, count);
                    }
                    return ParseRelease(json.ToString());
                }
            }
        }

        internal static bool IsAllowedRedirect(Uri uri)
        {
            return uri != null && uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttps && uri.Port == 443 &&
                uri.UserInfo.Length == 0 && uri.Fragment.Length == 0 &&
                (uri.DnsSafeHost.Equals("release-assets.githubusercontent.com", StringComparison.OrdinalIgnoreCase) ||
                 uri.DnsSafeHost.Equals("objects.githubusercontent.com", StringComparison.OrdinalIgnoreCase));
        }

        internal static string HashFile(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        internal static void VerifyFile(string path, AppRelease release)
        {
            if (new FileInfo(path).Length != release.Size ||
                !String.Equals(HashFile(path), release.Sha256, StringComparison.Ordinal))
                throw new InvalidDataException("The downloaded update does not match GitHub's SHA-256 digest and size.");
            Version version;
            if (!Version.TryParse(FileVersionInfo.GetVersionInfo(path).FileVersion, out version) || version != release.Version)
                throw new InvalidDataException("The downloaded executable version does not match the release tag.");
        }

        static DirectorySecurity StageSecurity()
        {
            DirectorySecurity security = new DirectorySecurity();
            security.SetAccessRuleProtection(true, false);
            security.SetOwner(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null));
            foreach (WellKnownSidType sid in new[] { WellKnownSidType.BuiltinAdministratorsSid, WellKnownSidType.LocalSystemSid })
                security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(sid, null), FileSystemRights.FullControl,
                    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            return security;
        }

        internal static string Download(AppRelease release)
        {
            string stage = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                StagePrefix + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage, StageSecurity());
            try
            {
                DownloadTo(release, Path.Combine(stage, DownloadName));
                return stage;
            }
            catch (Exception downloadError)
            {
                try { DeleteStage(stage); }
                catch (Exception cleanupError)
                {
                    throw new IOException("The update download failed and temporary files could not be removed from " + stage + ".",
                        new AggregateException(downloadError, cleanupError));
                }
                throw;
            }
        }

        internal static void DownloadTo(AppRelease release, string file)
        {
            if (release == null || release.Version == null || release.Download == null ||
                !String.Equals(release.Download.AbsoluteUri, DownloadPrefix + "v" + release.Version + "/" + AssetName, StringComparison.Ordinal) ||
                release.Size <= 0 || release.Size > MaximumBytes || release.Sha256 == null ||
                !Regex.IsMatch(release.Sha256, @"^[0-9a-f]{64}$"))
                throw new InvalidDataException("Invalid update download details.");
            Uri current = release.Download;
            for (int hop = 0; hop < 6; hop++)
            {
                if (hop != 0 && !IsAllowedRedirect(current))
                    throw new InvalidDataException("The update redirected to an unexpected location.");
                using (HttpWebResponse response = Request(current))
                {
                    int code = (int)response.StatusCode;
                    if (code == 301 || code == 302 || code == 303 || code == 307 || code == 308)
                    {
                        string location = response.Headers[HttpResponseHeader.Location];
                        if (String.IsNullOrEmpty(location)) throw new InvalidDataException("The update redirect has no destination.");
                        current = new Uri(current, location);
                        continue;
                    }
                    if (response.StatusCode != HttpStatusCode.OK || (response.ContentLength >= 0 && response.ContentLength != release.Size))
                        throw new InvalidDataException("GitHub returned an invalid update download.");
                    long total = 0;
                    using (Stream input = response.GetResponseStream())
                    using (FileStream output = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        byte[] buffer = new byte[65536];
                        int count;
                        while ((count = input.Read(buffer, 0, buffer.Length)) != 0)
                        {
                            total += count;
                            if (total > release.Size) throw new InvalidDataException("The update download is too large.");
                            output.Write(buffer, 0, count);
                        }
                    }
                    VerifyFile(file, release);
                    return;
                }
            }
            throw new InvalidDataException("Too many update redirects.");
        }

        static bool IsStage(string path)
        {
            string root = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)).TrimEnd(Path.DirectorySeparatorChar);
            string full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar);
            return String.Equals(Path.GetDirectoryName(full), root, StringComparison.OrdinalIgnoreCase) &&
                Regex.IsMatch(Path.GetFileName(full), "^" + StagePrefix + "[0-9a-f]{32}$") &&
                (!Directory.Exists(full) || (File.GetAttributes(full) & FileAttributes.ReparsePoint) == 0);
        }

        internal static void DeleteStage(string stage)
        {
            if (!IsStage(stage)) throw new InvalidDataException("Invalid update staging directory.");
            string download = Path.Combine(stage, DownloadName);
            string helper = Path.Combine(stage, HelperName);
            if (File.Exists(download)) File.Delete(download);
            if (File.Exists(helper)) File.Delete(helper);
            if (Directory.Exists(stage)) Directory.Delete(stage);
        }

        static string Arg(string value) { return "\"" + value + "\""; }

        internal static void StartHelper(string stage, AppRelease release)
        {
            string target = Application.ExecutablePath;
            string helper = Path.Combine(stage, HelperName);
            using (FileStream input = File.OpenRead(target))
            using (FileStream output = new FileStream(helper, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                input.CopyTo(output);
            string originalHash = HashFile(target);
            if (HashFile(helper) != originalHash)
                throw new InvalidDataException("The update helper does not match the running executable.");
            string token = Guid.NewGuid().ToString("N");
            using (EventWaitHandle ready = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\AMDHandheldUpdate-" + token))
            using (Process self = Process.GetCurrentProcess())
            {
                string args = "--apply-update " + Arg(target) + " " + self.Id + " " + self.StartTime.ToUniversalTime().Ticks +
                    " " + release.Size + " " + release.Sha256 + " " + release.Version + " " + originalHash + " " + token;
                Process.Start(new ProcessStartInfo(helper, args) { UseShellExecute = false, WorkingDirectory = stage });
                if (!ready.WaitOne(15000)) throw new IOException("The update helper did not start. The current application was not replaced.");
            }
        }

        internal static int Apply(string[] args)
        {
            string stage = Path.GetDirectoryName(Application.ExecutablePath);
            try
            {
                if (args.Length != 9 || !IsStage(stage) ||
                    !String.Equals(Path.GetFileName(Application.ExecutablePath), HelperName, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Invalid update helper arguments.");
                string target = Path.GetFullPath(args[1]);
                int pid = Int32.Parse(args[2], CultureInfo.InvariantCulture);
                long ticks = Int64.Parse(args[3], CultureInfo.InvariantCulture);
                AppRelease release = new AppRelease { Size = Int64.Parse(args[4], CultureInfo.InvariantCulture),
                    Sha256 = args[5], Version = new Version(args[6]) };
                if (release.Size <= 0 || release.Size > MaximumBytes ||
                    !Regex.IsMatch(release.Sha256, @"^[0-9a-f]{64}$") || !Regex.IsMatch(args[7], @"^[0-9a-f]{64}$") ||
                    !Regex.IsMatch(args[8], @"^[0-9a-f]{32}$"))
                    throw new InvalidDataException("Invalid update verification data.");
                using (Process parent = Process.GetProcessById(pid))
                {
                    if (parent.StartTime.ToUniversalTime().Ticks != ticks)
                        throw new InvalidOperationException("The original application process changed.");
                    using (EventWaitHandle ready = EventWaitHandle.OpenExisting(@"Local\AMDHandheldUpdate-" + args[8]))
                        ready.Set();
                    if (!parent.WaitForExit(60000))
                        throw new InvalidOperationException("The original application did not close in time.");
                }
                string download = Path.Combine(stage, DownloadName);
                string warning = ReplaceAndStart(target, download, release, args[7], delegate
                {
                    using (Process self = Process.GetCurrentProcess())
                        Process.Start(new ProcessStartInfo(target, "--finish-update " + Arg(stage) + " " + self.Id) {
                            UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(target) });
                });
                if (warning != null)
                    MessageBox.Show(warning, "AMD Handheld Driver Installer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show("The application update failed. " + ex.Message +
                    "\n\nTemporary files may remain at: " + stage,
                    "AMD Handheld Driver Installer", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }

        internal static string ReplaceAndStart(string target, string download, AppRelease release, string originalHash, Action startUpdated)
        {
            VerifyFile(download, release);
            if (HashFile(target) != originalHash) throw new InvalidDataException("The original executable changed while updating.");
            string suffix = Guid.NewGuid().ToString("N");
            string replacement = target + ".update-" + suffix;
            string backup = target + ".backup-" + suffix;
            bool copied = false;
            try
            {
                File.Copy(download, replacement, false);
                copied = true;
                VerifyFile(replacement, release);
                File.Replace(replacement, target, backup);
                copied = false;
                try { startUpdated(); }
                catch (Exception startError)
                {
                    try { File.Replace(backup, target, null); }
                    catch (Exception restoreError)
                    {
                        throw new IOException("The update could not restart and the backup could not be restored. Backup: " + backup,
                            new AggregateException(startError, restoreError));
                    }
                    throw new IOException("The update could not restart. The previous executable was restored.", startError);
                }
                try { File.Delete(backup); }
                catch (Exception ex)
                {
                    return "The update started, but the previous executable could not be removed:\n\n" + backup + "\n\n" + ex.Message;
                }
                return null;
            }
            finally
            {
                if (copied && File.Exists(replacement))
                {
                    try { File.Delete(replacement); }
                    catch (Exception ex) { MessageBox.Show("Could not remove temporary update file: " + replacement + "\n\n" + ex.Message); }
                }
            }
        }

        internal static void Finish(string[] args)
        {
            if (args.Length != 3 || !IsStage(args[1])) throw new InvalidDataException("Invalid update cleanup arguments.");
            int pid = Int32.Parse(args[2], CultureInfo.InvariantCulture);
            try
            {
                using (Process helper = Process.GetProcessById(pid))
                    if (!helper.WaitForExit(60000)) throw new IOException("The update helper did not exit.");
            }
            catch (ArgumentException) { }
            DeleteStage(args[1]);
        }
    }
}
