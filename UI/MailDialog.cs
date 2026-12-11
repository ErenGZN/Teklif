using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using TeklifApp.Core;

namespace TeklifApp.UI
{
    /// <summary>Seçili kayıtlı teklifi, belirtilen alıcıya ve yazıyla PDF eki olarak e-posta ile gönderir.</summary>
    public class MailDialog : Form
    {
        readonly SavedOffer offer;
        TextBox txtTo, txtCc, txtSubject, txtBody;
        Button btnSend;
        Label lblStatus;

        public MailDialog(SavedOffer offer)
        {
            this.offer = offer;
            var m = offer.Sheet;
            Text = "Teklifi E-posta ile Gönder";
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false;
            ClientSize = new Size(620, 520);

            int y = 14;
            Func<string, Control, int, Control> row = (label, ctl, h) =>
            {
                Controls.Add(new Label { Text = label, AutoSize = false, Size = new Size(120, 24), Location = new Point(14, y + 3), Font = Theme.UIBold });
                ctl.Location = new Point(138, y); ctl.Width = 468; if (h > 0) ctl.Height = h;
                Controls.Add(ctl); y += (h > 0 ? h : 26) + 10; return ctl;
            };
            txtTo = (TextBox)row("Alıcı (Kime)", new TextBox { Text = m.MusteriEposta ?? "" }, 0);
            txtCc = (TextBox)row("Bilgi (Cc)", new TextBox(), 0);
            string ad = string.IsNullOrWhiteSpace(m.ProjeAdi) ? "Teklif" : m.ProjeAdi;
            Func<string, string> fill = t => (t ?? "").Replace("{ad}", ad).Replace("{tarih}", offer.UpdatedAt.ToString("dd.MM.yyyy")).Replace("{tutar}", m.Money(m.Genel)).Replace("{no}", m.ProjeNo ?? "");
            txtSubject = (TextBox)row("Konu", new TextBox { Text = fill(App.Settings.MailSubject) }, 0);
            txtBody = (TextBox)row("Mesaj", new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true, Text = fill(App.Settings.MailBody) }, 220);

            string pdfName = OfferExport.SafeName(m.ProjeAdi) + "_" + offer.UpdatedAt.ToString("dd.MM.yyyy") + ".pdf";
            Controls.Add(new Label { Text = "📎 Ek: " + pdfName + "  (teklif PDF olarak otomatik eklenir)", AutoSize = true, Location = new Point(14, y), Tag = "sub" });
            y += 30;
            lblStatus = new Label { Text = MailService.Configured ? "" : "⚠ E-posta sunucusu tanımlı değil: Ayarlar > E-posta bölümünden SMTP bilgilerini girin.", AutoSize = false, Size = new Size(592, 36), Location = new Point(14, y), ForeColor = Color.FromArgb(200, 80, 60) };
            Controls.Add(lblStatus);
            y += 40;

            btnSend = Theme.MakeButton("✉  Gönder", async (s, e) => await Send(pdfName), false, 140); btnSend.Location = new Point(466, y);
            var cancel = Theme.MakeButton("Kapat", (s, e) => Close(), true, 90); cancel.Location = new Point(366, y);
            Controls.AddRange(new Control[] { btnSend, cancel });
            ClientSize = new Size(620, y + 56);
            Theme.Apply(this);
            lblStatus.ForeColor = Color.FromArgb(200, 80, 60);
        }

        async System.Threading.Tasks.Task Send(string pdfName)
        {
            if (string.IsNullOrWhiteSpace(txtTo.Text)) { MessageBox.Show("Lütfen alıcı e-posta adresini girin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            btnSend.Enabled = false; Cursor = Cursors.WaitCursor;
            string tmp = Path.Combine(Path.GetTempPath(), pdfName);
            try
            {
                lblStatus.ForeColor = Theme.P.Sub; lblStatus.Text = "PDF hazırlanıyor...";
                await ImageService.PrefetchAsync(offer.Sheet.Lines.Where(l => string.IsNullOrEmpty(l.CustomId)).Select(l => l.Kod));
                SheetRenderer.ClearImageCache();
                OfferExport.PdfTo(offer.Sheet, tmp);
                lblStatus.Text = "E-posta gönderiliyor...";
                await MailService.SendAsync(txtTo.Text, txtCc.Text, txtSubject.Text, txtBody.Text, tmp);
                MessageBox.Show("E-posta gönderildi: " + txtTo.Text, "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Close();
            }
            catch (Exception ex)
            {
                lblStatus.ForeColor = Color.FromArgb(200, 80, 60); lblStatus.Text = "Gönderilemedi: " + ex.Message;
            }
            finally { try { File.Delete(tmp); } catch { } Cursor = Cursors.Default; btnSend.Enabled = true; }
        }
    }
}
