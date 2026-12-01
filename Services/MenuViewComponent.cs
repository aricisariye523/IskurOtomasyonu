using IskurOtomasyon.Data;
using IskurOtomasyon.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyon.Services;

public class MenuOgesi
{
    public string Grup { get; set; } = "";
    public string Metin { get; set; } = "";
    public string Ikon { get; set; } = "";
    public string Controller { get; set; } = "";
    public string Action { get; set; } = "Index";
    public int Rozet { get; set; }
    public bool Kirmizi { get; set; }
    /// <summary>Aktif sayılması için eşleşmesi yeterli olan ek eylemler</summary>
    public string[] EkEylemler { get; set; } = Array.Empty<string>();
}

public class MenuModeli
{
    public Rol? Rol { get; set; }
    public List<MenuOgesi> Ogeler { get; set; } = new();
}

/// <summary>Role göre sağ menü. Rozet sayıları yalnızca ilgili rolün kapsamı için hesaplanır.</summary>
public class MenuViewComponent : ViewComponent
{
    private readonly AppDbContext _db;
    public MenuViewComponent(AppDbContext db) => _db = db;

    private static MenuOgesi O(string grup, string metin, string ikon, string c, string a = "Index", int rozet = 0, bool kirmizi = false, params string[] ek) =>
        new() { Grup = grup, Metin = metin, Ikon = ikon, Controller = c, Action = a, Rozet = rozet, Kirmizi = kirmizi, EkEylemler = ek };

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var rol = UserClaimsPrincipal.Rolu();
        int uid = UserClaimsPrincipal.KullaniciId();
        var m = new MenuModeli { Rol = rol };
        var l = m.Ogeler;

        switch (rol)
        {
            case Rol.Dekanlik:
            {
                int izin = await _db.IzinTalepleri.CountAsync(i => i.Durum == IzinDurumu.Bekliyor);
                int plan = await _db.AylikPlanlar.CountAsync(p => p.Durum == PlanDurumu.Gonderildi);
                int bildirim = await _db.DevamsizlikBildirimleri.CountAsync(b => b.Durum == BildirimDurumu.DekanligaIletildi);
                int ilisik = await _db.IlisikKesmeKayitlari.CountAsync(i => i.Durum == IlisikDurumu.Inceleniyor);
                l.Add(O("Genel", "Ana Panel", "ev", "Dekanlik"));
                l.Add(O("Öğrenci İşlemleri", "Öğrenciler", "kullanicilar", "Kayit", "Liste", ek: new[] { "Detay", "ProfilDuzenle" }));
                int birimsiz = await _db.Katilimlar.CountAsync(k => k.Durum == KatilimDurumu.Aktif && !k.BirimAtamalari.Any(a => a.BitisTarihi == null));
                l.Add(O("Öğrenci İşlemleri", "Birim Atama", "birim", "Dekanlik", "Atamalar", birimsiz));
                l.Add(O("Öğrenci İşlemleri", "Öğrenci Ekle / İçe Aktar", "arti", "Dekanlik", "OgrenciEkle", ek: new[] { "TopluEkle" }));
                l.Add(O("Öğrenci İşlemleri", "Plan Onayları", "takvim", "Dekanlik", "Planlar", plan, ek: new[] { "PlanDetay" }));
                l.Add(O("Öğrenci İşlemleri", "İzin Talepleri", "semsiye", "Dekanlik", "Izinler", izin, true));
                l.Add(O("Devam Takibi", "Karekod Oturumları", "qr", "Yoklama", "Oturumlar", ek: new[] { "Ekran" }));
                l.Add(O("Devam Takibi", "Günlük Devam / İmza Föyü", "gorev", "Devam", "Gunluk"));
                l.Add(O("Devam Takibi", "Devamsızlık Bildirimleri", "bayrak", "Dekanlik", "DevamsizlikBildirimleri", bildirim, true));
                l.Add(O("Değerlendirme", "Uyarılar", "uyari", "Dekanlik", "Uyarilar"));
                l.Add(O("Değerlendirme", "İlişik Kesme", "kullanici-x", "Dekanlik", "Ilisik", ilisik));
                l.Add(O("Değerlendirme", "Raporlar", "rapor", "Rapor"));
                l.Add(O("Tanımlar", "Program Dönemleri", "katman", "Tanimlar", "Donemler"));
                l.Add(O("Tanımlar", "Bölümler", "mezuniyet", "Tanimlar", "Bolumler"));
                l.Add(O("Tanımlar", "Çalışma Birimleri", "birim", "Tanimlar", "Birimler"));
                l.Add(O("Tanımlar", "Resmî Tatiller", "takvim", "Tanimlar", "Tatiller"));
                l.Add(O("Tanımlar", "Sınav Dönemleri", "kitap", "Tanimlar", "SinavDonemleri"));
                l.Add(O("Tanımlar", "Sistem Ayarları", "ayar", "Tanimlar", "Ayarlar"));
                l.Add(O("Tanımlar", "Kullanıcılar", "anahtar", "Tanimlar", "Kullanicilar"));
                l.Add(O("Tanımlar", "Denetim Kayıtları", "kalkan", "Dekanlik", "Denetim"));
                break;
            }
            case Rol.BolumBaskani:
            {
                int bolum = UserClaimsPrincipal.BolumId() ?? -1;
                int yeni = await _db.DevamsizlikBildirimleri.CountAsync(b => b.Durum == BildirimDurumu.Yeni && b.Katilim.Ogrenci.BolumId == bolum);
                l.Add(O("Genel", "Ana Panel", "ev", "Bolum"));
                l.Add(O("Bölüm", "Bölüm Öğrencileri", "kullanicilar", "Kayit", "Liste", ek: new[] { "Detay" }));
                int danismansiz = await _db.Katilimlar.CountAsync(k => k.Durum == KatilimDurumu.Aktif && k.Ogrenci.BolumId == bolum && !k.DanismanAtamalari.Any(a => a.BitisTarihi == null));
                l.Add(O("Bölüm", "Danışman Atamaları", "kullanici-ekle", "Bolum", "DanismanAtamalari", danismansiz));
                l.Add(O("Bölüm", "Devamsızlık Bildirimleri", "bayrak", "Bolum", "Bildirimler", yeni, true));
                l.Add(O("Bölüm", "Görev ve Değerlendirmeler", "gorev", "Bolum", "Gorevler"));
                l.Add(O("Devam Takibi", "Günlük Devam / İmza Föyü", "liste", "Devam", "Gunluk"));
                l.Add(O("Devam Takibi", "Karekod Oturumları", "qr", "Yoklama", "Oturumlar", ek: new[] { "Ekran" }));
                l.Add(O("Raporlar", "Raporlar", "rapor", "Rapor"));
                break;
            }
            case Rol.Danisman:
            {
                int acik = await _db.Gorevler.CountAsync(g => g.DanismanId == uid && g.Durum == GorevDurumu.Atandi);
                l.Add(O("Genel", "Ana Panel", "ev", "Danisman"));
                l.Add(O("Öğrencilerim", "Öğrencilerim", "kullanicilar", "Kayit", "Liste", ek: new[] { "Detay" }));
                l.Add(O("Öğrencilerim", "Görevler", "gorev", "Danisman", "Gorevler", acik));
                l.Add(O("Raporlar", "Raporlar", "rapor", "Rapor"));
                break;
            }
            case Rol.Ogrenci:
            {
                l.Add(O("Genel", "Ana Panel", "ev", "Ogrenci"));
                l.Add(O("Programım", "Çalışma Planım", "takvim", "Ogrenci", "Plan"));
                l.Add(O("Programım", "Karekod & Devam", "qr", "Ogrenci", "Devam"));
                l.Add(O("Programım", "İzinlerim", "semsiye", "Ogrenci", "Izinler"));
                l.Add(O("Programım", "Görevlerim", "gorev", "Ogrenci", "Gorevler"));
                l.Add(O("Programım", "Geçmiş Kayıtlarım", "gecmis", "Ogrenci", "Gecmis"));
                l.Add(O("Bilgilerim", "Profilim", "kullanici", "Ogrenci", "Profil"));
                l.Add(O("Bilgilerim", "Ders Programım", "kitap", "Ogrenci", "DersProgrami"));
                break;
            }
        }
        int okunmamis = await _db.Bildirimler.CountAsync(b => b.AliciId == uid && !b.Okundu);
        l.Add(O("Hesap", "Bildirimler", "zil", "Bildirim", "Index", okunmamis));
        l.Add(O("Hesap", "Şifre Değiştir", "kilit", "Hesap", "SifreDegistir"));
        return View(m);
    }
}
