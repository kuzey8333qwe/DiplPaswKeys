using System;
using System.Data;
using System.Data.SqlClient;
using System.Security.Cryptography;
using System.Drawing;
using System.Windows.Forms;
using static System.Windows.Forms.VisualStyles.VisualStyleElement;

namespace DiplPaswKeys
{
    public partial class Anaform : Form
    {
        private readonly CheckBox chkSifreGoster = new CheckBox();
        private Action<string> Uyar = mesaj => MessageBox.Show(mesaj); // testte kutu açılmasın diye değiştirilir
        private Action<string> HataKutusu = mesaj => MessageBox.Show(mesaj, "Veritabanı hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);

        public Anaform()
        {
            InitializeComponent();
            GizlilikAyarla();
        }

        // Tasarım dosyasına dokunmadan: şifre gizli gelir, "Göster" kutusu koddan eklenir.
        private void GizlilikAyarla()
        {
            txtSifre.UseSystemPasswordChar = true;

            chkSifreGoster.Name = "chkSifreGoster";
            chkSifreGoster.Text = "Göster";
            chkSifreGoster.AutoSize = true;
            chkSifreGoster.TabIndex = txtSifre.TabIndex;
            chkSifreGoster.CheckedChanged += (s, e) => txtSifre.UseSystemPasswordChar = !chkSifreGoster.Checked;
            txtSifre.Parent.Controls.Add(chkSifreGoster);
            // Tasarım farklı ölçeklerde olabilir: konum txtSifre'ye göre hesaplanır (sağına, dikeyde ortalı).
            chkSifreGoster.Location = new Point(txtSifre.Right + 6,
                txtSifre.Top + (txtSifre.Height - chkSifreGoster.PreferredSize.Height) / 2);

            // Liste yalnız okunur; şifre ve not sütunları (şifreli metin) görünmez.
            dataGridView1.ReadOnly = true;
            dataGridView1.AllowUserToAddRows = false;
            dataGridView1.AllowUserToDeleteRows = false;
            dataGridView1.DataBindingComplete += (s, e) =>
            {
                SutunGizle("sif_kul_sifre");
                SutunGizle("sif_notlar");
                SutunGizle("sif_kul_kod");
            };
        }

        private void SutunGizle(string ad)
        {
            if (dataGridView1.Columns.Contains(ad)) dataGridView1.Columns[ad].Visible = false;
        }

        private void Anaform_Load(object sender, EventArgs e)
        {
            txtKayitNo.Text = "0";
            hoşgeldinizToolStripMenuItem.Text += CLS.Myglobals.Aktif_kullanici_adi; //giren kişiyye dinamik olarak hoşgeldin der
            Griddoldur(); //form açıldııgnda data griddeki veriler veritabanından çekilsin diye
        }
        private void Griddoldur()
        {
            try
            {
                dataGridView1.DataSource = MYMODELS.SIFRELER.SIFRE_Listele(); // yalnız oturumdaki kullanıcının kayıtları
            }
            catch (SqlException ex)
            {
                HataGoster("Liste alınamadı", ex); // eldeki liste ekranda kalır
            }
        }
        private void button1_Click(object sender, EventArgs e)
        {

        }

        private void Anaform_FormClosing(object sender, FormClosingEventArgs e)
        {
            Application.Exit();
        }

        private void hoşgeldinizToolStripMenuItem_Click(object sender, EventArgs e)
        {

        }

        private void groupBox2_Enter(object sender, EventArgs e)
        {

        }

        private void btnKaydet_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtSiteAdi.Text))
            {
                Uyar("Site adı boş olamaz.");
                txtSiteAdi.Focus();
                return;
            }

            MYMODELS.SIFRELER.SIFRE sıf = new MYMODELS.SIFRELER.SIFRE()
            {
                sif_RECno = SeciliKayitNo(),
                sif_kul_adi_mail = txtKullaniciAdiMail.Text,
                sif_kul_sifre = txtSifre.Text,
                sif_notlar = txtNotlar.Text,
                sif_site_adi = txtSiteAdi.Text,
                sif_site_url = txtSiteUrl.Text,


            };
            int no;
            try
            {
                no = MYMODELS.SIFRELER.SIFRE_Kaydet(sıf);
            }
            catch (SqlException ex)
            {
                HataGoster("Kaydedilemedi", ex);
                return; // alanlar olduğu gibi kalır, kullanıcı düzeltip tekrar deneyebilir
            }

            if (no == 0)
            {
                Uyar("Güncellenecek kayıt bulunamadı.");
            }
            else
            {
                Uyar(sıf.sif_RECno == 0 ? "Kayıt başarılı" : "Güncelleme başarılı");
                txtKayitNo.Text = no.ToString();
            }
            Griddoldur();
        }

        private void HataGoster(string baslik, SqlException ex)
        {
            HataKutusu(baslik + ": " + ex.Message);
        }

        // Kutu boşsa ya da sayı değilse 0 döner: yani "seçili kayıt yok".
        private int SeciliKayitNo()
        {
            int no;
            return int.TryParse(txtKayitNo.Text, out no) ? no : 0;
        }

        private void btnSil_Click(object sender, EventArgs e)
        {
            int no = SeciliKayitNo();
            if (no <= 0)
            {
                MessageBox.Show("Önce listeden silinecek kaydı seçin.");
                return;
            }

            // Silme geri alınamaz: onay sorulur, varsayılan düğme "Hayır".
            DialogResult onay = MessageBox.Show(no + " numaralı kayıt (" + txtSiteAdi.Text + ") silinsin mi?", "Sil",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (onay != DialogResult.Yes) return;

            bool silindi;
            try
            {
                silindi = MYMODELS.SIFRELER.SIFRE_Sil(no);
            }
            catch (SqlException ex)
            {
                HataGoster("Silinemedi", ex);
                return;
            }

            MessageBox.Show(silindi ? "Silme başarılı" : "Silinecek kayıt bulunamadı.");
            temizle();
            Griddoldur();
        }

        private void btn_yeni_Click(object sender, EventArgs e)
        {
            temizle(); // eski kaydın alanları yeni kayda taşınmasın
        }

        private void dataGridView1_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0)
            {
                chkSifreGoster.Checked = false; // başka kayıt seçilince şifre yine gizlenir
                DataGridViewRow row = this.dataGridView1.Rows[e.RowIndex];
                // Liste şifreli metni taşır; yalnız tıklanan kayıt çözülür.
                string sifre, notlar;
                try
                {
                    sifre = CLS.Kasa.Coz(CLS.Kasa.SifreAlani, row.Cells["sif_kul_sifre"].Value as string);
                    notlar = CLS.Kasa.Coz(CLS.Kasa.NotAlani, row.Cells["sif_notlar"].Value as string);
                }
                catch (CryptographicException)
                {
                    // Alanlar boş kalır ve Kaydet kapanır: yarım veri bu kaydın üstüne yazılamaz. Sil çalışır.
                    temizle();
                    txtKayitNo.Text = row.Cells["sif_RECno"].Value.ToString();
                    btnKaydet.Enabled = false;
                    Uyar("Bu kayıt çözülemedi: verisi bozulmuş ya da başka bir anahtarla şifrelenmiş. Kayıt değiştirilmedi.");
                    return;
                }
                btnKaydet.Enabled = true;
                txtKayitNo.Text = row.Cells["sif_RECno"].Value.ToString();
                txtKullaniciAdiMail.Text = row.Cells["sif_kul_adi_mail"].Value.ToString();
                txtSifre.Text = sifre;
                txtNotlar.Text = notlar;
                txtSiteAdi.Text = row.Cells["sif_site_adi"].Value.ToString();
                txtSiteUrl.Text = row.Cells["sif_site_url"].Value.ToString();            //data gridden üstüne tıklanıldııgnda textboxlar dolsun diye
            }
        }
        void temizle()
        {
            chkSifreGoster.Checked = false;
            btnKaydet.Enabled = true;
            txtKayitNo.Text = "0"; // 0 = yeni kayıt; hiçbir kayda dokunmaz
            txtKullaniciAdiMail.Clear();
            txtSifre.Clear();
            txtNotlar.Clear();
            txtSiteAdi.Clear();
            txtSiteUrl.Clear();
        }
        private void btn_temizle_Click(object sender, EventArgs e)
        {
            temizle();
        }

        private void button4_Click(object sender, EventArgs e)
        {
            DialogResult result = MessageBox.Show("kullanıcı giriş panelinden çıkılsın mı", CLS.Myglobals.Marka, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (result == DialogResult.Yes)
                Application.Exit();
        }

        private void button5_Click(object sender, EventArgs e)
        {
            DialogResult result = MessageBox.Show("kullanıcı giriş panelinden çıkılsın mı", CLS.Myglobals.Marka, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (result == DialogResult.Yes)
                Application.Exit();
        }
        private void maviToolStripMenuItem_Click(object sender, EventArgs e)
        {
            this.BackColor=Color.Blue;
        }

        private void turuncuToolStripMenuItem_Click(object sender, EventArgs e)
        {
            this.BackColor = Color.Orange;
        }

        private void yeşilToolStripMenuItem_Click(object sender, EventArgs e)
        {
            this.BackColor = Color.Green;
        }

        private void hakkımdaToolStripMenuItem_Click(object sender, EventArgs e)
        {
            MessageBox.Show("Kuzey Ata Kılıç · Bilgisayar Programcılığı");
        }

        private void kolayErişimToolStripMenuItem_Click(object sender, EventArgs e)
        {

        }
    }
}
