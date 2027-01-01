using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DshLauncher
{
    // 自更新：读取仓库 essentials-app Release 的 latest.json 清单（或附件直链兜底），比对版本、下载、替换重启
    internal static class Updater
    {
        public static string ManifestUrl
        {
            get
            {
                return "https://github.com/" + Cfg.Repo + "/releases/download/" + Cfg.UpdateTag + "/" + Cfg.ManifestName;
            }
        }

        public static string AssetUrl
        {
            get
            {
                return "https://github.com/" + Cfg.Repo + "/releases/download/" + Cfg.UpdateTag + "/" + Uri.EscapeDataString(Cfg.UpdateAsset);
            }
        }

        public static List<string> MirrorUrls(string url)
        {
            List<string> list = new List<string>();
            list.Add(url);
            list.Add("https://ghproxy.net/" + url);
            list.Add("https://gh-proxy.com/" + url);
            return list;
        }

        public static int CompareVersion(string a, string b)
        {
            string[] x = (a ?? "").Trim().TrimStart('v', 'V').Split('.');
            string[] y = (b ?? "").Trim().TrimStart('v', 'V').Split('.');
            int n = Math.Max(x.Length, y.Length);
            for (int i = 0; i < n; i++)
            {
                int xi = 0, yi = 0;
                if (i < x.Length) int.TryParse(x[i], out xi);
                if (i < y.Length) int.TryParse(y[i], out yi);
                if (xi != yi) return xi < yi ? -1 : 1;
            }
            return 0;
        }

        // 返回 (新版本号, 下载地址)；无更新返回 null
        public static string[] Check(out string error)
        {
            error = "";
            string lastErr = "";
            foreach (string u in MirrorUrls(ManifestUrl))
            {
                try
                {
                    int status;
                    string txt = Net.Request("GET", u, null, null, null, 20000, out status);
                    if (status == 404) { error = "no_release"; return null; }
                    if (status != 200) { lastErr = "http_" + status; continue; }
                    Dictionary<string, object> o = Net.ParseJson(txt);
                    if (o == null) { lastErr = "bad_manifest"; continue; }
                    string ver = Net.Str(o, "version");
                    string url = Net.Str(o, "url");
                    if (ver.Length == 0) { lastErr = "bad_manifest"; continue; }
                    if (CompareVersion(ver, Cfg.Ver) <= 0) return null;
                    if (url.Length == 0) url = AssetUrl;
                    return new string[] { ver, url };
                }
                catch (Exception ex) { lastErr = ex.Message; }
            }
            error = string.IsNullOrEmpty(lastErr) ? "net_failed" : lastErr;
            return null;
        }

        public static string Download(string url, Action<long, long> progress)
        {
            string path = Path.Combine(Path.GetTempPath(), "essentials-new-" + DateTime.Now.ToString("yyyyMMddHHmmss") + ".exe");
            Exception lastErr = null;
            foreach (string u in MirrorUrls(url))
            {
                try
                {
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(u);
                    req.Method = "GET";
                    req.Timeout = 30000;
                    req.ReadWriteTimeout = 60000;
                    req.UserAgent = "essentials-app/" + Cfg.Ver;
                    req.AllowAutoRedirect = true;
                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    using (Stream st = resp.GetResponseStream())
                    using (FileStream f = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        long total = resp.ContentLength;
                        long done = 0;
                        byte[] buf = new byte[131072];
                        int n;
                        while ((n = st.Read(buf, 0, buf.Length)) > 0)
                        {
                            f.Write(buf, 0, n);
                            done += n;
                            if (progress != null) progress(done, total > 0 ? total : done);
                        }
                    }
                    return path;
                }
                catch (Exception ex)
                {
                    lastErr = ex;
                    try { if (File.Exists(path)) File.Delete(path); } catch { }
                }
            }
            throw lastErr ?? new IOException("download failed");
        }

        // 生成替换脚本并退出本进程
        public static void InstallAndRestart(string newPath)
        {
            string exe = Application.ExecutablePath;
            string dir = Path.GetDirectoryName(exe);
            string staged = Path.Combine(dir, ".essentials.new.exe");
            File.Copy(newPath, staged, true);
            string bat = Path.Combine(dir, ".essentials-update-" + Process.GetCurrentProcess().Id + ".bat");
            string lines = "@echo off\r\n"
                + "ping 127.0.0.1 -n 3 >nul\r\n"
                + ":retry\r\n"
                + "move /y \"" + staged + "\" \"" + exe + "\" >nul 2>&1\r\n"
                + "if errorlevel 1 (ping 127.0.0.1 -n 2 >nul & goto retry)\r\n"
                + "start \"\" \"" + exe + "\"\r\n"
                + "del /f /q \"%~f0\"\r\n";
            File.WriteAllText(bat, lines, Encoding.Default);
            ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", "/c \"" + bat + "\"");
            psi.WindowStyle = ProcessWindowStyle.Hidden;
            psi.CreateNoWindow = true;
            psi.UseShellExecute = false;
            Process.Start(psi);
            Application.Exit();
        }
    }
}
