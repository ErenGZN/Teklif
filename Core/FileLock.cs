using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace TeklifApp.Core
{
    /// <summary>
    /// Ağ klasöründe birden fazla bilgisayarın aynı dosyaya aynı anda yazmasını sıraya sokar.
    /// Kilit, açık tutulan bir dosya tutamacıdır (FileShare.None): uygulama kapansa/çökse bile Windows otomatik bırakır, "takılı kilit" kalmaz.
    /// Süre dolarsa (ör. ağ sorunu) işlem kilitsiz devam eder; veri kaybı yerine gecikmeyi tercih ederiz.
    /// </summary>
    public sealed class FileLock : IDisposable
    {
        FileStream fs;
        FileLock(FileStream f) { fs = f; }
        public bool Held { get { return fs != null; } }

        public static FileLock Acquire(string path, int timeoutMs = 8000)
        {
            var sw = Stopwatch.StartNew();
            var rnd = new Random();
            while (true)
            {
                try
                {
                    var f = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
                    return new FileLock(f);
                }
                catch (IOException)
                {
                    if (sw.ElapsedMilliseconds > timeoutMs) return new FileLock(null);
                    Thread.Sleep(80 + rnd.Next(120));
                }
                catch (UnauthorizedAccessException) { return new FileLock(null); }
                catch (Exception) { return new FileLock(null); }
            }
        }

        public void Dispose() { try { if (fs != null) fs.Dispose(); } catch { } fs = null; }
    }
}
