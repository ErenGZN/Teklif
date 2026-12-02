using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace TeklifApp.Core
{
    public class TaskStatus
    {
        public bool Running { get; set; }
        public long Started { get; set; }
        public long LastRun { get; set; }
        public bool Ok { get; set; } = true;
        public string Msg { get; set; } = "";
    }

    /// <summary>
    /// Görevlerin canlı durumu (çalışıyor / başarılı / hata). Hem uygulama hem arka plan (--run-task) süreci aynı dosyaya yazar;
    /// "Görev Ofisleri" ekranı bu dosyayı okuyarak animasyonu sürer.
    /// </summary>
    public static class TaskMonitor
    {
        static string FileP => Path.Combine(Paths.Root, "taskstatus.json");

        public static Dictionary<string, TaskStatus> Load()
        {
            for (int i = 0; i < 3; i++)
            {
                try
                {
                    if (!File.Exists(FileP)) return new Dictionary<string, TaskStatus>();
                    using (var fs = new FileStream(FileP, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (var sr = new StreamReader(fs, Encoding.UTF8))
                        return JsonSerializer.Deserialize<Dictionary<string, TaskStatus>>(sr.ReadToEnd()) ?? new Dictionary<string, TaskStatus>();
                }
                catch { Thread.Sleep(30); }
            }
            return new Dictionary<string, TaskStatus>();
        }

        static void Mutate(Action<Dictionary<string, TaskStatus>> act)
        {
            using (var m = new Mutex(false, "TeklifApp.TaskStatus"))
            {
                try { m.WaitOne(3000); } catch (AbandonedMutexException) { }
                try
                {
                    var d = Load(); act(d);
                    File.WriteAllText(FileP, JsonSerializer.Serialize(d), Encoding.UTF8);
                }
                catch { }
                finally { try { m.ReleaseMutex(); } catch { } }
            }
        }

        static List<string> Ids(string job, string taskId)
        {
            if (!string.IsNullOrEmpty(taskId)) return new List<string> { taskId };
            return App.Settings.Tasks.Where(t => t.Job == job).Select(t => t.Id).ToList();
        }

        public static void Begin(string job, string taskId)
        {
            var ids = Ids(job, taskId);
            if (ids.Count == 0) return;
            Mutate(d => { foreach (var id in ids) { TaskStatus s; if (!d.TryGetValue(id, out s)) { s = new TaskStatus(); d[id] = s; } s.Running = true; s.Started = DateTime.Now.Ticks; } });
        }

        public static void End(string job, string taskId, string result)
        {
            var ids = Ids(job, taskId);
            if (ids.Count == 0) return;
            string err = (result ?? "").Split('\n').FirstOrDefault(l => l.Contains("HATA")) ?? "";
            Mutate(d => { foreach (var id in ids) { TaskStatus s; if (!d.TryGetValue(id, out s)) { s = new TaskStatus(); d[id] = s; } s.Running = false; s.LastRun = DateTime.Now.Ticks; s.Ok = err == ""; s.Msg = err; } });
        }

        public static TimeSpan Interval(TaskItem t)
        {
            int n = Math.Max(1, t.Every);
            switch (t.Unit)
            {
                case "Dakika": return TimeSpan.FromMinutes(n);
                case "Saat": return TimeSpan.FromHours(n);
                case "Hafta": return TimeSpan.FromDays(7 * n);
                case "Ay": return TimeSpan.FromDays(30 * n);
                default: return TimeSpan.FromDays(n);
            }
        }
    }
}
