using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DiplPaswKeys
{
    public partial class Login : Form
    {
        public Login()
        {
            InitializeComponent();
        }

        private void button2_Click(object sender, EventArgs e)
        {
            Close();
        }

        private void button1_Click(object sender, EventArgs e)
        {
            string hata;
            bool girildi;
            Cursor.Current = Cursors.WaitCursor; // anahtar türetme bilerek yavaştır (birkaç saniye sürer)
            try
            {
                girildi = OturumAc(txt_kullanici_adi.Text, txt_şifre.Text, out hata);
            }
            finally
            {
                Cursor.Current = Cursors.Default;
            }

            if (girildi)
            {
                this.Hide(); 
                new Anaform().ShowDialog();
            }
            else
            {
                MessageBox.Show(hata);
            }
        }

        // Şifreyi doğrular, kasayı açar, oturumu kurar. Kasa açılamazsa giriş yapılmaz.
        private static bool OturumAc(string kod, string parola, out string hata)
        {
            hata = null;
            try
            {
                string kayitliKod;
                string kullaniciAdi = CLS.Giris.Dene(kod, parola, out kayitliKod);
                if (kullaniciAdi == null)
                {
                    TimeSpan kalan = CLS.Giris.KalanBekleme;
                    hata = kalan > TimeSpan.Zero
                        ? "Çok fazla hatalı deneme. " + Math.Ceiling(kalan.TotalSeconds) + " saniye bekleyin."
                        : "Bilgiler Hatalı";
                    return false;
                }
                CLS.Kasa.Ac(kayitliKod, parola);
                CLS.Myglobals.Aktif_kullanici_adi = kullaniciAdi;
                CLS.Myglobals.Aktif_kullanici_kodu = CLS.Kasa.Sahip;
                return true;
            }
            catch (SqlException ex)
            {
                hata = "Giriş yapılamadı. sql\\03-kayit-sahibi-ve-sifreleme.sql betiği SSMS'te çalıştırıldı mı?\n\n" + ex.Message;
            }
            catch (CryptographicException ex)
            {
                hata = "Giriş yapılamadı. " + ex.Message;
            }
            return false;
        }

        private void textBox1_TextChanged(object sender, EventArgs e)
        {

        }

        private void button3_Click(object sender, EventArgs e)
        {
            DialogResult result = MessageBox.Show("kullanıcı giriş panelinden çıkılsın mı", CLS.Myglobals.Marka, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (result == DialogResult.Yes)
                Application.Exit();
        }

        private void Login_Load(object sender, EventArgs e)
        {

        }
    }
}
