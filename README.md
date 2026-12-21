# DiplPaswKeys

Kullanıcıların şifrelerini güvenli bir şekilde saklayabilecekleri bir şifre yönetim uygulaması geliştirmeyi amaçlayan proje (C#, Windows Forms, SQL Server).

## Bu projenin hikayesi

Bu uygulamayı 2024'te, Bilgisayar Programcılığı okurken yazdım. Hedefim basitti: şifreler bir yerde dursun; ekleyeyim, göreyim, sileyim. Ekranda çalışıyordu, bana da yetmişti.

2026'nın sonunda koda geri döndüm ve bu sefer "güvenli mi, gerçekten doğru mu çalışıyor?" diye sordum. Claude Code ile yaptığım incelemede cevap "hayır" çıktı:

- Uygulama SQL injection'a açıktı.
- Giriş şifresi veritabanında düz metin duruyordu.
- Yeni kayıt ekleyince uygulama onu 1 numara sanıyordu. Bir sonraki "Kaydet" ilk kaydın üstüne yazabilirdi.
- Veritabanı hata verse bile ekranda "başarılı" yazıyordu.

Bunları tek tek düzelttik, test ekledik ve ekranda denedik. En çok şunu öğrendim: bir şeyin çalışıyor görünmesi, doğru çalıştığı anlamına gelmiyor. Testler geçerken bile hata oradaydı, çünkü hiçbiri o yolu denemiyordu.

Sırada saklanan şifreleri AES ile şifrelemek var. **O bitene kadar bu uygulamaya gerçek şifre koymayın.**
