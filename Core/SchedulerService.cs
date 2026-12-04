using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace TeklifApp.Core
{
    /// <summary>
    /// Görevleri Windows Görev Zamanlayıcı (schtasks) ile kaydeder. Böylece uygulama kapalı olsa bile
    /// (kullanıcı oturumu açıkken) belirlenen aralıklarda "TeklifApp.exe --run-task İŞ" çalışır.
    /// </summary>
    public static class SchedulerService
    {
        static string Folder => "TeklifApp\\" + App.Form;      // her formun görevleri ayrı klasörde

        public static readonly string[] Units = { "Dakika", "Saat", "Gün", "Hafta", "Ay" };
        public static string[] Jobs
        {
            get
            {
                if (App.IsKurumsal) return new[] { "Tumu", "Maliyet", "Maliyetler", "Calisma", "Urunler", "Kurlar" };
                if (App.IsOnline) return new[] { "Tumu", "Maliyet", "Urunler", "Kurlar" };
                return new[] { "Tumu", "Urunler", "Kurlar" };
            }
        }

        static string ExePath()
        {
            string p = Process.GetCurrentProcess().MainModule?.FileName;
            if (string.IsNullOrEmpty(p) || p.EndsWith("dotnet.exe", StringComparison.OrdinalIgnoreCase))
                p = Path.Combine(AppContext.BaseDirectory, "TeklifApp.exe");
            return p;
        }

        static string Run(string args, out int code)
        {
            var psi = new ProcessStartInfo("schtasks.exe", args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            try
            {
                using (var p = Process.Start(psi))
                {
                    string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                    p.WaitForExit(20000);
                    code = p.ExitCode;
                    return o;
                }
            }
            catch (Exception ex) { code = -1; return ex.Message; }
        }

        /// <summary>Mevcut TeklifApp görevlerini siler ve ayarlardaki görevleri yeniden oluşturur.</summary>
        public static string Apply(IList<TaskItem> tasks)
        {
            var sb = new StringBuilder();
            int code;
            // Eski görevleri temizle
            string q = Run("/Query /FO CSV /NH", out code);
            foreach (var line in q.Split('\n'))
            {
                string l = line.Trim();
                if (l.StartsWith("\"\\" + Folder + "\\") || (App.IsKurumsal && IsLegacy(l)))
                {
                    string name = l.Split(',')[0].Trim('"');
                    int c2; Run("/Delete /TN \"" + name + "\" /F", out c2);
                }
            }

            string exe = ExePath();
            int ok = 0;
            foreach (var t in tasks.Where(x => x.Enabled))
            {
                string sc, mo = Math.Max(1, t.Every).ToString(), extra = "";
                string time = ValidTime(t.StartTime);
                switch (t.Unit)
                {
                    case "Dakika": sc = "MINUTE"; mo = Math.Min(Math.Max(1, t.Every), 1439).ToString(); break;
                    case "Saat": sc = "HOURLY"; mo = Math.Min(Math.Max(1, t.Every), 23).ToString(); extra = " /ST " + time; break;
                    case "Hafta": sc = "WEEKLY"; mo = Math.Min(Math.Max(1, t.Every), 52).ToString(); extra = " /D MON /ST " + time; break;
                    case "Ay": sc = "MONTHLY"; mo = Math.Min(Math.Max(1, t.Every), 12).ToString(); extra = " /D 1 /ST " + time; break;
                    default: sc = "DAILY"; extra = " /ST " + time; break;
                }
                string tr = "\\\"" + exe + "\\\" --run-task " + t.Job;
                string args = "/Create /TN \"" + Folder + "\\" + t.Id + "\" /TR \"" + tr + "\" /SC " + sc + " /MO " + mo + extra + " /F";
                string outp = Run(args, out code);
                if (code == 0) ok++;
                else sb.AppendLine("'" + t.Name + "' kaydedilemedi: " + outp.Trim());
            }
            sb.Insert(0, ok + " görev Windows Görev Zamanlayıcı'ya kaydedildi.\n");
            return sb.ToString().Trim();
        }

        /// <summary>Eski sürümlerin (v1.0/1.1) alt klasörsüz kaydettiği görevler: \TeklifApp\id</summary>
        static bool IsLegacy(string line)
        {
            const string pre = "\"\\TeklifApp\\";
            if (!line.StartsWith(pre)) return false;
            string rest = line.Substring(pre.Length).Split(',')[0].Trim('"');
            return rest.Length > 0 && rest.IndexOf('\\') < 0;
        }

        static string ValidTime(string s)
        {
            TimeSpan ts;
            if (TimeSpan.TryParse(s, out ts)) return ts.Hours.ToString("00") + ":" + ts.Minutes.ToString("00");
            return "08:00";
        }
    }

    /// <summary>Arayüzsüz çalışma: Görev Zamanlayıcı "TeklifApp.exe --run-task İŞ" ile çağırır.</summary>
    public static class Headless
    {
        public static int Run(string job, string taskId = null)
        {
            try
            {
                string res = SyncService.RunAsync(job, null, default, taskId).GetAwaiter().GetResult();
                File.AppendAllText(Paths.LogFile, DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss") + " [" + job + "]\n" + res + "\n\n", Encoding.UTF8);
                return 0;
            }
            catch (Exception ex)
            {
                try { File.AppendAllText(Paths.LogFile, DateTime.Now + " [" + job + "] HATA: " + ex + "\n", Encoding.UTF8); } catch { }
                return 1;
            }
        }
    }
}
