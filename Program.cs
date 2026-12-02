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
            App.Init();

            // Windows Görev Zamanlayıcı:  TeklifApp.exe --run-task Tumu   (arayüzsüz, arka planda çalışır)
            int idx = Array.IndexOf(args, "--run-task");
            if (idx >= 0)
            {
                string job = idx + 1 < args.Length ? args[idx + 1] : "Tumu";
                int ti = Array.IndexOf(args, "--task-id");
                return Headless.Run(job, ti >= 0 && ti + 1 < args.Length ? args[ti + 1] : null);
            }

            bool created;
            using (var mtx = new Mutex(true, "TeklifApp.SingleInstance", out created))
            {
                if (!created)
                {
                    MessageBox.Show("Uygulama zaten açık.", "Teklif Formu", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return 0;
                }
                ApplicationConfiguration.Initialize();
                Application.Run(new MainForm());
            }
            return 0;
        }
    }
}
