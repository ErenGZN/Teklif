using System;
using System.Threading;
using System.Windows.Forms;
using TeklifApp.Core;
using TeklifApp.UI;

namespace TeklifApp
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            int fi = Array.IndexOf(args, "--form");
            int idx = Array.IndexOf(args, "--run-task");
            // Arka plan görevi: --form verilmemişse (eski görevler) Kurumsal form kabul edilir; arayüz açılışında son kullanılan form
            string formArg = fi >= 0 && fi + 1 < args.Length ? args[fi + 1] : (idx >= 0 ? "Kurumsal" : null);
            App.Init(formArg);

            // Windows Görev Zamanlayıcı:  TeklifApp.exe --run-task Tumu --form Online   (arayüzsüz, arka planda çalışır)
            if (idx >= 0)
            {
                string job = idx + 1 < args.Length ? args[idx + 1] : "Tumu";
                int ti = Array.IndexOf(args, "--task-id");
                return Headless.Run(job, ti >= 0 && ti + 1 < args.Length ? args[ti + 1] : null);
            }

            // Ekran ölçekleme: "Sabit" mod tasarımı her bilgisayarda aynı tutar (pencere oluşmadan önce ayarlanmalıdır)
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetHighDpiMode(App.Global.DpiMode == "Net" ? HighDpiMode.PerMonitorV2 : HighDpiMode.DpiUnaware);

            bool created;
            using (var mtx = new Mutex(true, "TeklifApp.SingleInstance", out created))
            {
                if (!created)
                {
                    MessageBox.Show("Uygulama zaten açık.", "Teklif Formu", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return 0;
                }
                Application.Run(new MainForm());
            }
            return 0;
        }
    }
}
