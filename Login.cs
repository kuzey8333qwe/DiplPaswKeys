using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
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
            string kayitliKod;
            string kullaniciAdi = CLS.Giris.Dene(txt_kullanici_adi.Text, txt_şifre.Text, out kayitliKod);
            if (kullaniciAdi != null)
            {
                CLS.Myglobals.Aktif_kullanici_adi = kullaniciAdi;
                CLS.Myglobals.Aktif_kullanici_kodu = kayitliKod;

                this.Hide(); 
                new Anaform().ShowDialog();

            }
            else 
            {
                MessageBox.Show("Bilgiler Hatalı");
            }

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
