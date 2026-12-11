using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Text;
using System.Threading.Tasks;

namespace TeklifApp.Core
{
    /// <summary>SMTP ile e-posta gönderimi (Ayarlar > E-posta). Şifre ayar dosyasında gizlenmiş olarak saklanır.</summary>
    public static class MailService
    {
        public static bool Configured => !string.IsNullOrWhiteSpace(App.Settings.MailHost);

        static IEnumerable<string> Split(string s)
        {
            return (s ?? "").Split(new[] { ';', ',', ' ', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x != "");
        }

        public static async Task SendAsync(string to, string cc, string subject, string body, string attachment)
        {
            var s = App.Settings;
            if (!Configured) throw new Exception("E-posta sunucusu tanımlı değil. Ayarlar > E-posta bölümünden SMTP bilgilerini girin.");
            string user = s.MailUser ?? "", pass = Secret.Unprotect(s.MailPassEnc);
            string from = string.IsNullOrWhiteSpace(s.MailFrom) ? user : s.MailFrom;
            if (string.IsNullOrWhiteSpace(from)) throw new Exception("Gönderen e-posta adresi tanımlı değil (Ayarlar > E-posta).");
            var tos = Split(to).ToList();
            if (tos.Count == 0) throw new Exception("Alıcı e-posta adresi girilmedi.");

            using (var msg = new MailMessage())
            {
                msg.From = new MailAddress(from, s.MailFromName ?? "", Encoding.UTF8);
                foreach (var a in tos) msg.To.Add(a);
                foreach (var a in Split(cc)) msg.CC.Add(a);
                msg.Subject = subject ?? ""; msg.SubjectEncoding = Encoding.UTF8;
                msg.Body = body ?? ""; msg.BodyEncoding = Encoding.UTF8; msg.IsBodyHtml = false;
                if (!string.IsNullOrEmpty(attachment)) msg.Attachments.Add(new Attachment(attachment));
                using (var c = new SmtpClient(s.MailHost, s.MailPort))
                {
                    c.EnableSsl = s.MailSsl; c.Timeout = 90000; c.DeliveryMethod = SmtpDeliveryMethod.Network;
                    if (!string.IsNullOrWhiteSpace(user)) c.Credentials = new NetworkCredential(user, pass);
                    await c.SendMailAsync(msg).ConfigureAwait(false);
                }
            }
        }
    }
}
