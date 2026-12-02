using System;
using System.Drawing;
using System.Windows.Forms;
using WindowsFormsApp56;

namespace Yoklama.Ogretmen
{
    /// <summary>Öğretmen girişi (POST /api/auth/giris).</summary>
    public class GirisForm : Form
    {
        private readonly OgretmenIstemcisi _istemci;
        private readonly TextBox txtEposta = new TextBox();
        private readonly TextBox txtSifre = new TextBox();
        private readonly Button btnGiris = new Button();
        private readonly Label lblHata = new Label();

        public GirisForm(OgretmenIstemcisi istemci)
        {
            _istemci = istemci;
            ArayuzuKur();
        }

        private void ArayuzuKur()
        {
            Text = "Yoklama Sistemi - Öğretmen Girişi";
            Font = Tema.YaziNormal;
            ClientSize = new Size(440, 480);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;

            var kart = new Kart { Location = new Point(40, 36), Size = new Size(360, 408) };

            var logo = new Logo { Location = new Point(158, 26), Size = new Size(44, 44) };
            var lblBaslik = new Label
            {
                Text = "Öğretmen Girişi",
                Font = new Font("Segoe UI Semibold", 15F),
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(0, 80),
                Size = new Size(360, 34)
            };
            var lblAlt = new Label
            {
                Text = "Yüz tanımalı yoklama sistemi",
                ForeColor = Tema.SolukMetin,
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(0, 112),
                Size = new Size(360, 22)
            };

            var lblEposta = new Label { Text = "E-posta", Font = Tema.YaziKalin, Location = new Point(30, 150), AutoSize = true };
            txtEposta.Location = new Point(30, 172);
            txtEposta.Width = 300;
            txtEposta.Font = new Font("Segoe UI", 11F);
            txtEposta.PlaceholderText = "ornek@okul.edu.tr";

            var lblSifre = new Label { Text = "Şifre", Font = Tema.YaziKalin, Location = new Point(30, 214), AutoSize = true };
            txtSifre.Location = new Point(30, 236);
            txtSifre.Width = 300;
            txtSifre.Font = new Font("Segoe UI", 11F);
            txtSifre.UseSystemPasswordChar = true;

            lblHata.Location = new Point(30, 272);
            lblHata.Size = new Size(300, 40);
            lblHata.ForeColor = Tema.TehlikeRenk;
            lblHata.Font = Tema.YaziKucuk;

            btnGiris.Text = "Giriş Yap";
            btnGiris.Location = new Point(30, 314);
            btnGiris.Size = new Size(300, 42);
            btnGiris.Font = Tema.YaziKalin;
            btnGiris.Click += async (s, e) => await GirisYapAsync();

            var lblSunucu = new Label
            {
                Text = "Sunucu: " + _istemci.Adres.TrimEnd('/'),
                ForeColor = Tema.PasifMetin,
                Font = Tema.YaziKucuk,
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(0, 370),
                Size = new Size(360, 20)
            };

            kart.Controls.AddRange(new Control[]
            {
                logo, lblBaslik, lblAlt, lblEposta, txtEposta, lblSifre, txtSifre, lblHata, btnGiris, lblSunucu
            });
            Controls.Add(kart);

            AcceptButton = btnGiris;
            Tema.Birincil(btnGiris);
            Tema.Uygula(this);
            Shown += (s, e) => txtEposta.Focus();
        }

        private async System.Threading.Tasks.Task GirisYapAsync()
        {
            lblHata.Text = "";
            if (string.IsNullOrWhiteSpace(txtEposta.Text) || string.IsNullOrEmpty(txtSifre.Text))
            {
                lblHata.Text = "E-posta ve şifreyi girin.";
                return;
            }

            btnGiris.Enabled = false;
            btnGiris.Text = "Giriş yapılıyor...";
            try
            {
                await _istemci.GirisYapAsync(txtEposta.Text.Trim(), txtSifre.Text);
                DialogResult = DialogResult.OK;
            }
            catch (InvalidOperationException ex)
            {
                lblHata.Text = ex.Message.Replace("Giriş yapılamadı: ", "");
                txtSifre.SelectAll();
                txtSifre.Focus();
            }
            finally
            {
                btnGiris.Enabled = true;
                btnGiris.Text = "Giriş Yap";
            }
        }
    }
}
