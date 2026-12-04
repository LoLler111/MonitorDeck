using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace MonitorDeck
{
    class ReleaseInfo
    {
        public Version Version;
        public string Tag, Notes, ExeUrl, ShaUrl, PageUrl;
        public string VersionText { get { return Updater.Format(Version); } }
    }

    // Aggiornamenti dalle release GitHub: controlla l'ultima versione, scarica MonitorDeck.exe,
    // verifica l'impronta SHA-256 e sostituisce l'exe in uso (rinominandolo in .old).
    static class Updater
    {
        const string ExeAsset = "MonitorDeck.exe";
        const string ShaAsset = "MonitorDeck.exe.sha256";

        public static Version Current { get { return Parse(AppInfo.Version); } }
        public static string ReleasesUrl { get { return AppInfo.RepoUrl + "/releases"; } }
        public static string ChangelogUrl { get { return AppInfo.RepoUrl + "/blob/main/CHANGELOG.md"; } }

        public static string Format(Version v)
        {
            if (v == null) return "?";
            return v.Build >= 0 ? v.Major + "." + v.Minor + "." + v.Build : v.Major + "." + v.Minor;
        }

        public static Version Parse(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return null;
            string t = tag.Trim().TrimStart('v', 'V');
            int dash = t.IndexOfAny(new char[] { '-', '+' });
            if (dash >= 0) t = t.Substring(0, dash);
            Version v;
            if (!Version.TryParse(t, out v)) return null;
            return new Version(v.Major, v.Minor, Math.Max(0, v.Build));
        }

        static WebClient Client()
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
            WebClient wc = new WebClient();
            wc.Encoding = Encoding.UTF8;
            wc.Headers[HttpRequestHeader.UserAgent] = "MonitorDeck-Updater/" + AppInfo.Version;
            return wc;
        }

        // null = nessuna release pubblicata.
        // Niente API REST di GitHub (api.github.com): senza token permette 60 richieste l'ora per indirizzo IP, in comune
        // fra tutti i PC della stessa rete. github.com/<repo>/releases/latest rimanda invece alla pagina dell'ultima
        // release (.../releases/tag/v2.2.0) senza quel limite: dal tag si ricavano i link dei file, che hanno sempre
        // lo stesso nome, e le note si leggono da CHANGELOG.md di quel tag su raw.githubusercontent.com, la stessa
        // sezione che il workflow di release mette nelle note su GitHub.
        public static ReleaseInfo FetchLatest()
        {
            string tag = LatestTag();
            if (tag == null) return null;
            ReleaseInfo info = new ReleaseInfo();
            info.Tag = tag;
            info.Version = Parse(tag);
            if (info.Version == null) throw new Exception("Versione della release non riconosciuta: " + tag);
            string escaped = Uri.EscapeDataString(tag);
            info.PageUrl = ReleasesUrl + "/tag/" + escaped;
            info.ExeUrl = ReleasesUrl + "/download/" + escaped + "/" + ExeAsset;
            info.ShaUrl = ReleasesUrl + "/download/" + escaped + "/" + ShaAsset;
            // Le note servono solo se la versione è nuova; se non arrivano si aggiorna lo stesso.
            if (info.Version > Current)
            {
                try
                {
                    using (WebClient wc = Client())
                        info.Notes = ChangelogSection(wc.DownloadString("https://raw.githubusercontent.com/" + AppInfo.RepoOwner + "/" + AppInfo.RepoName + "/" + escaped + "/CHANGELOG.md"), Format(info.Version));
                }
                catch (WebException) { }
            }
            return info;
        }

        // Tag dell'ultima release letto dal rimando di github.com/<repo>/releases/latest; null se non ce n'è nessuna
        // (allora GitHub rimanda all'elenco delle release, o risponde 404).
        static string LatestTag()
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(ReleasesUrl + "/latest");
            req.Method = "HEAD";
            req.AllowAutoRedirect = false;
            req.UserAgent = "MonitorDeck-Updater/" + AppInfo.Version;
            req.Timeout = 20000;
            HttpWebResponse r;
            try { r = (HttpWebResponse)req.GetResponse(); }
            catch (WebException ex)
            {
                HttpWebResponse er = ex.Response as HttpWebResponse;
                if (er != null && er.StatusCode == HttpStatusCode.NotFound) return null;
                throw;
            }
            using (r)
            {
                int code = (int)r.StatusCode;
                if (code < 300 || code >= 400) throw new Exception("Risposta di GitHub inattesa (" + code + ")");
                return TagFromLocation(r.Headers[HttpResponseHeader.Location]);
            }
        }

        // "https://github.com/LoLler111/MonitorDeck/releases/tag/v2.2.0" -> "v2.2.0"
        public static string TagFromLocation(string location)
        {
            if (string.IsNullOrEmpty(location)) return null;
            const string marker = "/releases/tag/";
            int i = location.IndexOf(marker, StringComparison.Ordinal);
            if (i < 0) return null;
            string tag = location.Substring(i + marker.Length);
            int end = tag.IndexOfAny(new char[] { '?', '#', '/' });
            if (end >= 0) tag = tag.Substring(0, end);
            tag = Uri.UnescapeDataString(tag);
            return tag.Length == 0 ? null : tag;
        }

        // La sezione "## [2.2.0] - data" di CHANGELOG.md, fino alla sezione successiva o ai link in fondo
        // (come il passo "Note di rilascio dal CHANGELOG" di release.yml). null se manca.
        public static string ChangelogSection(string changelog, string version)
        {
            if (changelog == null) return null;
            StringBuilder sb = new StringBuilder();
            bool inside = false;
            foreach (string raw in changelog.Replace("\r\n", "\n").Split('\n'))
            {
                if (raw.StartsWith("## ["))
                {
                    if (inside) break;
                    if (raw.StartsWith("## [" + version + "]")) inside = true;
                    continue;
                }
                if (!inside) continue;
                if (Regex.IsMatch(raw, @"^\[.+\]: ")) break;
                sb.Append(raw).Append('\n');
            }
            string text = sb.ToString().Trim();
            return text.Length == 0 ? null : text;
        }

        public static string Download(ReleaseInfo r)
        {
            if (string.IsNullOrEmpty(r.ExeUrl)) throw new Exception("La release non contiene " + ExeAsset + ".");
            string exe = Application.ExecutablePath;
            string tmp = exe + ".download";
            if (File.Exists(tmp)) File.Delete(tmp);
            using (WebClient wc = Client()) wc.DownloadFile(r.ExeUrl, tmp);

            byte[] data = File.ReadAllBytes(tmp);
            if (data.Length < 10000 || data[0] != 'M' || data[1] != 'Z')
            {
                File.Delete(tmp);
                throw new Exception("Il file scaricato non è un eseguibile valido.");
            }
            if (!string.IsNullOrEmpty(r.ShaUrl))
            {
                string expected;
                using (WebClient wc = Client()) expected = wc.DownloadString(r.ShaUrl);
                expected = expected.Trim().Split(new char[] { ' ', '\t', '*', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)[0].ToLowerInvariant();
                string actual;
                using (SHA256 sha = SHA256.Create()) actual = BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
                if (actual != expected)
                {
                    File.Delete(tmp);
                    throw new Exception("L'impronta SHA-256 del file scaricato non corrisponde.");
                }
            }
            return tmp;
        }

        // Sostituisce l'exe in uso e avvia la nuova versione, che aspetta la chiusura di questa.
        public static void ReplaceAndRestart(string downloaded)
        {
            string exe = Application.ExecutablePath;
            string old = exe + ".old";
            try { if (File.Exists(old)) File.Delete(old); }
            catch { old = exe + "." + DateTime.Now.Ticks + ".old"; }
            File.Move(exe, old);
            try { File.Move(downloaded, exe); }
            catch { File.Move(old, exe); throw; }
            ProcessStartInfo psi = new ProcessStartInfo(exe, "--updated");
            psi.WorkingDirectory = Path.GetDirectoryName(exe);
            psi.UseShellExecute = false;
            Process.Start(psi);
        }

        // All'avvio: elimina l'exe della versione precedente (puo' essere ancora bloccato per qualche istante).
        public static void CleanupOld()
        {
            Thread t = new Thread(delegate()
            {
                try
                {
                    string exe = Application.ExecutablePath;
                    string dir = Path.GetDirectoryName(exe);
                    string name = Path.GetFileName(exe);
                    for (int i = 0; i < 20; i++)
                    {
                        bool left = false;
                        foreach (string f in Directory.GetFiles(dir, name + "*.old"))
                        {
                            try { File.Delete(f); } catch { left = true; }
                        }
                        if (!left) break;
                        Thread.Sleep(500);
                    }
                    string dl = exe + ".download";
                    if (File.Exists(dl)) File.Delete(dl);
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        // Le note di rilascio sono in Markdown: le rendo leggibili come testo semplice.
        public static string NotesToText(string md)
        {
            if (string.IsNullOrEmpty(md)) return "Nessuna nota di rilascio.";
            StringBuilder sb = new StringBuilder();
            foreach (string raw in md.Replace("\r\n", "\n").Split('\n'))
            {
                string line = raw.TrimEnd();
                string t = line.TrimStart();
                t = Regex.Replace(t, @"\[([^\]]+)\]\([^)]+\)", "$1");
                t = t.Replace("**", "").Replace("`", "");
                if (t.StartsWith("#"))
                {
                    t = t.TrimStart('#').Trim();
                    if (sb.Length > 0) sb.Append("\r\n");
                    sb.Append(t.ToUpperInvariant()).Append("\r\n");
                }
                else if (t.StartsWith("- ") || t.StartsWith("* "))
                {
                    int indent = line.Length - line.TrimStart().Length;
                    sb.Append(new string(' ', 2 + indent)).Append("•  ").Append(t.Substring(2).Trim()).Append("\r\n");
                }
                else sb.Append(t).Append("\r\n");
            }
            return sb.ToString().Trim();
        }
    }
}
