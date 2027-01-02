using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace DshLauncher
{
    // 调色板（沿用启动器的视觉语言：白底、发丝线、蓝色主按钮）
    internal static class Ui
    {
        public static readonly Color Page = Color.FromArgb(0xFF, 0xFF, 0xFF);
        public static readonly Color Hair = Color.FromArgb(0xE2, 0xE7, 0xEE);
        public static readonly Color LogBg = Color.FromArgb(0xF9, 0xFB, 0xFD);
        public static readonly Color Ink = Color.FromArgb(0x1A, 0x22, 0x33);
        public static readonly Color Sub = Color.FromArgb(0x8A, 0x94, 0xA6);
        public static readonly Color Green = Color.FromArgb(0x16, 0x9E, 0x70);
        public static readonly Color Blue = Color.FromArgb(0x25, 0x6F, 0xEB);
        public static readonly Color Red = Color.FromArgb(0xC6, 0x3C, 0x34);
        public static readonly Color Amber = Color.FromArgb(0xC2, 0x65, 0x0A);
        public static readonly Color Grey = Color.FromArgb(0x3A, 0x48, 0x5E);
        public static readonly Color BtnBorder = Color.FromArgb(0xD2, 0xDB, 0xE7);
        public static readonly Color RedBorder = Color.FromArgb(0xEC, 0xB2, 0xAC);
        public static readonly Color Ghost = Color.FromArgb(0xCE, 0xD5, 0xE0);
        public static readonly Color BlueSoft = Color.FromArgb(0xEE, 0xF4, 0xFE);
        public static readonly Color HoverBg = Color.FromArgb(0xF5, 0xF8, 0xFC);
        public static readonly Color PressBg = Color.FromArgb(0xEB, 0xF1, 0xF9);
        public static readonly Color ContentBg = Color.FromArgb(0xF6, 0xF8, 0xFB);
    }

    internal static class Cfg
    {
        public const string AppName = "新机开荒助手";
        public const string Ver = "1.3.0";
        public const string ServerBase = "http://114.55.151.46/essentials";
        public const string Repo = "ycnaFancy/new-pc-essentials";
        public const string UpdateTag = "essentials-app";
        public const string UpdateAsset = "xinji-assistant.exe";
        public const string ManifestName = "latest.json";

        public static string ExeDir;
        public static float Dpi = 96f;

        public static int Px(double v)
        {
            int r = (int)Math.Round(v * Dpi / 96.0);
            return r;
        }

        public static float Sc
        {
            get { return Dpi / 96f; }
        }

        public static string ClientId
        {
            get
            {
                string id = Ini.Get("clientId", "");
                if (string.IsNullOrEmpty(id))
                {
                    id = Guid.NewGuid().ToString("N");
                    Ini.Set("clientId", id);
                }
                return id;
            }
        }
    }

    internal static class Net
    {
        public static void Init()
        {
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; } catch { }
            try { ServicePointManager.Expect100Continue = false; } catch { }
            try { ServicePointManager.DefaultConnectionLimit = 32; } catch { }
        }

        public static string Request(string method, string url, string contentType, string body,
            Dictionary<string, string> headers, int timeoutMs, out int status)
        {
            return Request(method, url, contentType, body, headers, timeoutMs, out status, false);
        }

        public static string Request(string method, string url, string contentType, string body,
            Dictionary<string, string> headers, int timeoutMs, out int status, bool direct)
        {
            Exception last = null;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try { return RequestOnce(method, url, contentType, body, headers, timeoutMs, out status, direct); }
                catch (WebException we)
                {
                    last = we;
                    if (we.Response != null) throw;
                }
                catch (IOException ioe) { last = ioe; }
                if (attempt < 2) Thread.Sleep(300 + attempt * 500);
            }
            throw last ?? new IOException("request failed");
        }

        static string RequestOnce(string method, string url, string contentType, string body,
            Dictionary<string, string> headers, int timeoutMs, out int status, bool direct)
        {
            status = 0;
            Init();
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = method;
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.UserAgent = "essentials-app/" + Cfg.Ver;
            req.Accept = "application/json";
            req.KeepAlive = false;
            req.ProtocolVersion = HttpVersion.Version11;
            try { req.ServicePoint.Expect100Continue = false; } catch { }
            if (direct) req.Proxy = null;
            if (!string.IsNullOrEmpty(contentType)) req.ContentType = contentType;
            if (headers != null)
            {
                foreach (KeyValuePair<string, string> kv in headers)
                    req.Headers[kv.Key] = kv.Value;
            }
            if (body != null)
            {
                byte[] data = Encoding.UTF8.GetBytes(body);
                req.ContentLength = data.Length;
                using (Stream s = req.GetRequestStream()) s.Write(data, 0, data.Length);
            }
            HttpWebResponse resp = null;
            try { resp = (HttpWebResponse)req.GetResponse(); }
            catch (WebException we)
            {
                resp = we.Response as HttpWebResponse;
                if (resp == null) throw;
            }
            using (resp)
            {
                status = (int)resp.StatusCode;
                using (Stream s = resp.GetResponseStream())
                {
                    if (s == null) return "";
                    using (StreamReader r = new StreamReader(s, Encoding.UTF8))
                        return r.ReadToEnd();
                }
            }
        }

        public static Dictionary<string, object> ParseJson(string text)
        {
            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                ser.MaxJsonLength = int.MaxValue;
                ser.RecursionLimit = 200;
                return ser.DeserializeObject(text) as Dictionary<string, object>;
            }
            catch { return null; }
        }

        public static string Quote(string s)
        {
            JavaScriptSerializer ser = new JavaScriptSerializer();
            return ser.Serialize(s ?? "");
        }

        public static string Str(Dictionary<string, object> o, string key)
        {
            if (o == null || !o.ContainsKey(key) || o[key] == null) return "";
            return Convert.ToString(o[key]);
        }

        public static bool Bool(Dictionary<string, object> o, string key)
        {
            if (o == null || !o.ContainsKey(key) || o[key] == null) return false;
            try { return Convert.ToBoolean(o[key]); }
            catch { return false; }
        }

        public static long Long(Dictionary<string, object> o, string key)
        {
            if (o == null || !o.ContainsKey(key) || o[key] == null) return 0;
            try { return Convert.ToInt64(o[key]); }
            catch { return 0; }
        }

        public static string ServerPost(string path, string json, int timeoutMs, out int status)
        {
            return Request("POST", Cfg.ServerBase + path, "application/json", json, null, timeoutMs, out status, true);
        }

        public static string ServerGet(string path, int timeoutMs, out int status)
        {
            return Request("GET", Cfg.ServerBase + path, null, null, null, timeoutMs, out status, true);
        }
    }

    // 软件条目：由 Release JSON 解析而来
    internal sealed class AppItem
    {
        public string Tag;
        public string Name;
        public string Version;
        public string Desc;
        public string AssetName;
        public string Url;
        public long Size;
        public string Sha256;
        public string Digest;
        public string Category;
        // 版本来源：upstream=原主仓库直连；repo=本仓库 Release；fallback=上游不可用时的备用包
        public string Source;
        public bool Fallback;
        public string Upstream;
        public string FallbackReason;

        // 分类顺序（界面按此顺序出分类标签）
        public static readonly string[] CategoryOrder = new string[]
        {
            "Rust", "社交通讯", "办公浏览", "系统工具", "网络工具", "开发工具", "游戏娱乐", "影音工具", "其他"
        };

        // 按 Release tag 归分类：每款软件只归一类；Rust / Tauri 实现的软件单独归入「Rust」
        public static string CategoryOf(string tag)
        {
            string t = (tag ?? "").ToLowerInvariant();
            if (t.StartsWith("arke-") || t.StartsWith("frame-rust-") || t.StartsWith("argus-")
                || t.StartsWith("ctx-menu-manager-") || t.StartsWith("clash-verge") || t.StartsWith("tools3000-"))
                return "Rust";
            if (t.StartsWith("qq-") || t.StartsWith("wechat-")) return "社交通讯";
            if (t.StartsWith("wps-") || t.StartsWith("google-chrome")) return "办公浏览";
            if (t.StartsWith("7zip-") || t.StartsWith("revo-uninstaller-") || t.StartsWith("rime-weasel-") || t.StartsWith("tbtool-")) return "系统工具";
            if (t.StartsWith("uu-remote-") || t.StartsWith("motrix-")) return "网络工具";
            if (t.StartsWith("git-for-windows-")) return "开发工具";
            if (t == "steam") return "游戏娱乐";
            if (t.StartsWith("ev-capture")) return "影音工具";
            return "其他";
        }

        public static AppItem FromRelease(Dictionary<string, object> rel)
        {
            string tag = Net.Str(rel, "tag_name");
            AppItem it = new AppItem();
            it.Tag = tag;
            it.Name = NiceName(tag, Net.Str(rel, "name"));
            string v = Net.Str(rel, "version");
            it.Version = v.Length > 0 ? v : VersionOf(tag);
            it.Desc = FirstParagraph(Net.Str(rel, "body"));
            it.Category = CategoryOf(tag);
            it.Source = Net.Str(rel, "source");
            it.Fallback = Net.Bool(rel, "fallback");
            it.Upstream = Net.Str(rel, "upstream");
            it.FallbackReason = Net.Str(rel, "fallback_reason");
            object[] assets = rel.ContainsKey("assets") ? rel["assets"] as object[] : null;
            if (assets != null)
            {
                foreach (object a in assets)
                {
                    Dictionary<string, object> d = a as Dictionary<string, object>;
                    if (d == null) continue;
                    string n = Net.Str(d, "name");
                    // 上游 Release 常同时挂 arm64 与 x64 安装包，按名字排除 arm64
                    if (n.IndexOf("arm64", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    if (n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || n.EndsWith(".msi", StringComparison.OrdinalIgnoreCase)
                        || n.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                    {
                        it.AssetName = n;
                        it.Url = Net.Str(d, "browser_download_url");
                        it.Size = Net.Long(d, "size");
                        it.Digest = Net.Str(d, "digest");
                        if (it.Digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                            it.Sha256 = it.Digest.Substring(7).Trim().ToUpperInvariant();
                        break;
                    }
                }
            }
            return it;
        }

        static string NiceName(string tag, string name)
        {
            string t = tag.ToLowerInvariant();
            if (t.StartsWith("wps-")) return "WPS Office 纯净办公版";
            if (t.StartsWith("7zip-")) return "7-Zip";
            if (t.StartsWith("qq-")) return "QQ（腾讯）";
            if (t.StartsWith("wechat-")) return "微信电脑版";
            if (t.StartsWith("google-chrome")) return "Google Chrome 离线安装包";
            if (t.StartsWith("uu-remote-")) return "网易 UU 远程";
            if (t.StartsWith("clash-verge")) return "Clash Verge";
            if (t.StartsWith("argus-")) return "Argus";
            if (t.StartsWith("tools3000-")) return "Tools3000 工具箱";
            if (t.StartsWith("ctx-menu-manager-")) return "右键菜单管理器";
            if (t.StartsWith("revo-uninstaller-")) return "Revo Uninstaller Free";
            if (t.StartsWith("arke-")) return "Arke 文件资源管理器";
            if (t.StartsWith("frame-rust-")) return "frame-rust 动态壁纸引擎";
            if (t == "steam") return "Steam 游戏平台";
            if (t.StartsWith("git-for-windows-")) return "Git for Windows";
            if (t.StartsWith("rime-weasel-")) return "小狼毫输入法（Rime）";
            if (t.StartsWith("motrix-")) return "Motrix 下载器";
            if (t.StartsWith("tbtool-")) return "图吧工具箱";
            if (t.StartsWith("ev-capture")) return "EV 录屏";
            if (!string.IsNullOrEmpty(name)) return name;
            return tag;
        }

        static string VersionOf(string tag)
        {
            string t = tag.ToLowerInvariant();
            if (t == "steam") return "官方最新安装器";
            if (t == "google-chrome") return "官方 64 位离线包";
            if (t.StartsWith("wps-office-")) return "12.8.2.20324（固定）";
            if (t.StartsWith("7zip-")) return "26.07";
            if (t.StartsWith("qq-")) return "9.9.38";
            if (t.StartsWith("wechat-")) return "4.2.2";
            if (t.StartsWith("uu-remote-")) return "4.52.1";
            if (t.StartsWith("clash-verge-")) return "2.6.0";
            if (t.StartsWith("argus-")) return "0.10.1";
            if (t.StartsWith("tools3000-")) return "1.7.25";
            if (t.StartsWith("ctx-menu-manager-")) return "2.1.0";
            if (t.StartsWith("revo-uninstaller-")) return "2.7.5";
            if (t.StartsWith("arke-")) return "0.15.2";
            if (t.StartsWith("frame-rust-")) return "3.9.1";
            if (t.StartsWith("git-for-windows-")) return "2.56.1.2";
            if (t.StartsWith("rime-weasel-")) return "0.18.0";
            if (t.StartsWith("motrix-")) return "2.7.3";
            if (t.StartsWith("tbtool-")) return "2027.01";
            if (t.StartsWith("ev-capture-")) return "5.6.0";
            int p = tag.LastIndexOf('-');
            if (p >= 0 && p < tag.Length - 1)
            {
                string v = tag.Substring(p + 1);
                if (char.IsDigit(v[0])) return v;
            }
            return "";
        }

        static string FirstParagraph(string body)
        {
            if (string.IsNullOrEmpty(body)) return "";
            string[] lines = body.Replace("\r", "").Split('\n');
            foreach (string raw in lines)
            {
                string s = raw.Trim();
                if (s.Length == 0) continue;
                if (s.StartsWith("#")) { s = s.TrimStart('#').Trim(); if (s.Length > 0) return Clip(s, 70); continue; }
                if (s.StartsWith("-") || s.StartsWith("✅") || s.StartsWith(">")) continue;
                return Clip(s, 70);
            }
            return "";
        }

        static string Clip(string s, int n)
        {
            return s.Length <= n ? s : s.Substring(0, n - 1) + "…";
        }

        public static string SizeText(long b)
        {
            if (b <= 0) return "";
            double mb = b / 1048576.0;
            if (mb >= 1024) return (mb / 1024.0).ToString("0.00") + " GB";
            if (mb >= 1) return mb.ToString("0.00") + " MB";
            return (b / 1024.0).ToString("0") + " KB";
        }
    }
}
