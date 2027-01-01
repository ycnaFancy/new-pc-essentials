using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace DshLauncher
{
    internal enum DlState { Pending, Running, Done, Failed, Skipped }

    internal sealed class DlTask
    {
        public AppItem Item;
        public DlState State = DlState.Pending;
        public long Done;
        public long Total;
        public string Status = "";
        public string Mirror = "";
        public string FinalPath = "";
        public string Error = "";
    }

    // 并行下载器：默认 GitHub 原链直连，慢/失败自动切公益镜像（ghproxy.net、gh-proxy.com），支持断点续传与 SHA-256 校验
    internal static class DownloadManager
    {
        public const int Workers = 3;
        const int StallMs = 25000;

        public static List<string> Mirrors(string url)
        {
            List<string> list = new List<string>();
            list.Add(url);
            list.Add("https://ghproxy.net/" + url);
            list.Add("https://gh-proxy.com/" + url);
            return list;
        }

        public static void Run(List<DlTask> tasks, string dir, Action<DlTask> onUpdate, Func<bool> cancelled)
        {
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            Queue<DlTask> q = new Queue<DlTask>();
            object gate = new object();
            foreach (DlTask t in tasks) { t.State = DlState.Pending; t.Status = "等待中"; t.Done = 0; t.Error = ""; onUpdate(t); q.Enqueue(t); }
            List<Thread> workers = new List<Thread>();
            for (int w = 0; w < Workers; w++)
            {
                Thread th = new Thread(delegate ()
                {
                    while (true)
                    {
                        if (cancelled != null && cancelled()) return;
                        DlTask t;
                        lock (gate) { if (q.Count == 0) return; t = q.Dequeue(); }
                        try
                        {
                            DownloadOne(t, dir, onUpdate, cancelled);
                        }
                        catch (Exception ex)
                        {
                            t.State = DlState.Failed;
                            t.Error = ex.Message;
                            t.Status = "失败：" + Shorten(ex.Message);
                            if (cancelled != null && cancelled()) { t.State = DlState.Failed; t.Status = "已取消"; }
                            onUpdate(t);
                        }
                    }
                });
                th.IsBackground = true;
                th.Start();
                workers.Add(th);
            }
            foreach (Thread th in workers) th.Join();
        }

        static string Shorten(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Replace("\r", " ").Replace("\n", " ").Trim();
            return s.Length > 60 ? s.Substring(0, 59) + "…" : s;
        }

        static void DownloadOne(DlTask t, string dir, Action<DlTask> onUpdate, Func<bool> cancelled)
        {
            AppItem it = t.Item;
            if (string.IsNullOrEmpty(it.AssetName) || string.IsNullOrEmpty(it.Url)) throw new Exception("该条目没有可用附件");
            string finalPath = Path.Combine(dir, it.AssetName);
            string partPath = finalPath + ".part";

            // 已存在且完整（大小与哈希都对）则跳过
            if (File.Exists(finalPath) && (it.Size <= 0 || new FileInfo(finalPath).Length == it.Size))
            {
                if (string.IsNullOrEmpty(it.Sha256) || HashOf(finalPath) == it.Sha256)
                {
                    t.State = DlState.Skipped;
                    t.Status = "已存在，跳过";
                    t.Done = t.Total = it.Size;
                    t.FinalPath = finalPath;
                    onUpdate(t);
                    return;
                }
            }

            t.State = DlState.Running;
            t.Total = it.Size;
            onUpdate(t);

            List<string> urls = Mirrors(it.Url);
            Exception lastErr = null;
            int attempt = 0;
            int mirrorIdx = 0;
            for (int round = 0; round < 2; round++)
            {
                foreach (string url in urls)
                {
                    if (cancelled != null && cancelled()) throw new OperationCanceledException("已取消");
                    mirrorIdx++;
                    t.Mirror = MirrorName(url);
                    t.Status = t.Mirror + (round > 0 ? "（第二次尝试）" : "");
                    onUpdate(t);
                    long before = File.Exists(partPath) ? new FileInfo(partPath).Length : 0;
                    try
                    {
                        DownloadFrom(url, partPath, it, t, cancelled, onUpdate);
                        break;
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex)
                    {
                        lastErr = ex;
                        long after = File.Exists(partPath) ? new FileInfo(partPath).Length : 0;
                        // 若这次从该镜像一个字节都没拿到，继续试下一个镜像；若拿到了一些数据只是中途断了，也可以换镜像续传
                        attempt++;
                        if (round == 1 && url == urls[urls.Count - 1]) throw new IOException("所有下载通道均失败：" + Shorten(lastErr.Message));
                    }
                }
                if (File.Exists(partPath) && (it.Size <= 0 || new FileInfo(partPath).Length >= it.Size)) break;
            }

            // 校验
            if (it.Size > 0 && new FileInfo(partPath).Length != it.Size)
                throw new IOException("文件大小不符（" + new FileInfo(partPath).Length + " ≠ " + it.Size + "）");
            if (!string.IsNullOrEmpty(it.Sha256))
            {
                string got = HashOf(partPath);
                if (!string.Equals(got, it.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    try { File.Delete(partPath); } catch { }
                    throw new IOException("SHA-256 校验不一致，已删除残包，请重试");
                }
            }
            if (File.Exists(finalPath)) File.Delete(finalPath);
            File.Move(partPath, finalPath);
            t.FinalPath = finalPath;
            t.State = DlState.Done;
            t.Done = t.Total = new FileInfo(finalPath).Length;
            t.Status = "已完成" + (string.IsNullOrEmpty(it.Sha256) ? "" : " · 校验通过");
            onUpdate(t);
        }

        static string MirrorName(string url)
        {
            if (url.StartsWith("https://ghproxy.net/")) return "镜像 ghproxy.net";
            if (url.StartsWith("https://gh-proxy.com/")) return "镜像 gh-proxy.com";
            return "GitHub 直连";
        }

        static void DownloadFrom(string url, string partPath, AppItem it, DlTask t, Func<bool> cancelled, Action<DlTask> onUpdate)
        {
            long have = File.Exists(partPath) ? new FileInfo(partPath).Length : 0;
            if (it.Size > 0 && have > it.Size) { try { File.Delete(partPath); } catch { } have = 0; }
            if (it.Size > 0 && have == it.Size) return;

            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.Timeout = 30000;
            req.ReadWriteTimeout = StallMs;
            req.AllowAutoRedirect = true;
            req.UserAgent = "essentials-app/" + Cfg.Ver;
            if (have > 0) req.AddRange(have);

            DateTime lastTick = DateTime.MinValue;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            {
                int code = (int)resp.StatusCode;
                if (code != 200 && code != 206) throw new IOException("HTTP " + code);
                bool append = (code == 206) && have > 0;
                if (!append) have = 0;
                long total = it.Size > 0 ? it.Size : (resp.ContentLength > 0 ? resp.ContentLength + have : 0);
                t.Total = total;
                using (Stream st = resp.GetResponseStream())
                using (FileStream fs = new FileStream(partPath, append ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    byte[] buf = new byte[131072];
                    int n;
                    while ((n = st.Read(buf, 0, buf.Length)) > 0)
                    {
                        if (cancelled != null && cancelled()) throw new OperationCanceledException("已取消");
                        fs.Write(buf, 0, n);
                        have += n;
                        t.Done = have;
                        t.Total = total;
                        DateTime now = DateTime.UtcNow;
                        if ((now - lastTick).TotalMilliseconds >= 200)
                        {
                            lastTick = now;
                            onUpdate(t);
                        }
                    }
                    fs.Flush();
                }
                // 未拿到所需字节数：视为被中途掐断，抛出让上层换镜像/重试续传
                if (it.Size > 0 && have < it.Size) throw new IOException("连接提前结束（已收 " + have + " / " + it.Size + "）");
            }
        }

        public static string HashOf(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream fs = File.OpenRead(path))
            {
                byte[] h = sha.ComputeHash(fs);
                StringBuilder sb = new StringBuilder(h.Length * 2);
                foreach (byte b in h) sb.Append(b.ToString("X2"));
                return sb.ToString();
            }
        }
    }
}
