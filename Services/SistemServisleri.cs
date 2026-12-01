using System.Globalization;
using IskurOtomasyon.Data;
using IskurOtomasyon.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyon.Services;

/// <summary>Parametrik kurallar. Değerler Sistem Ayarları ekranından değiştirilebilir.</summary>
public static class AyarAnahtar
{
    public const string VarsayilanIzinHakki = "VarsayilanIzinHakki";
    public const string IzinUyariKalanGun = "IzinUyariKalanGun";
    public const string SaglikRaporuKotadanDuser = "SaglikRaporuKotadanDuser";
    public const string DevamsizlikSiniri = "DevamsizlikSiniri";
    public const string DevamsizlikUyariEsigi = "DevamsizlikUyariEsigi";
    public const string HaftalikEnAzGun = "HaftalikEnAzGun";
    public const string HaftalikEnFazlaGun = "HaftalikEnFazlaGun";
    public const string TamGunDakika = "TamGunDakika";
    public const string YarimGunDakika = "YarimGunDakika";
    public const string PlanKilitGunu = "PlanKilitGunu";
    public const string KarekodYenilemeSaniye = "KarekodYenilemeSaniye";
    public const string GunlukUcret = "GunlukUcret";
    public const string IzinliGunUcretli = "IzinliGunUcretli";

    public static readonly (string Anahtar, string Deger, string Aciklama)[] Varsayilanlar =
    {
        (VarsayilanIzinHakki, "10", "Yeni katılımlara verilen toplam izin hakkı (gün)."),
        (IzinUyariKalanGun, "2", "Kalan izin bu değere eşit/altındaysa uyarı gösterilir (gün)."),
        (SaglikRaporuKotadanDuser, "0", "Sağlık raporu izin kotasından düşsün mü? (1 = evet, 0 = hayır)"),
        (DevamsizlikSiniri, "5", "Devamsızlık sınırı (gün). Aşan öğrenciler ilişik kesme değerlendirmesine düşer."),
        (DevamsizlikUyariEsigi, "3", "Bu sayıya ulaşan devamsızlıkta uyarı verilir (gün)."),
        (HaftalikEnAzGun, "1", "Haftada planlanması gereken en az gün."),
        (HaftalikEnFazlaGun, "3", "Haftada planlanabilecek en fazla gün."),
        (TamGunDakika, "480", "Tam gün çalışma süresi (dakika)."),
        (YarimGunDakika, "240", "Yarım gün çalışma süresi (dakika)."),
        (PlanKilitGunu, "5", "Ayın bu gününden sonra öğrenci o ayın gönderilmiş planını değiştiremez."),
        (KarekodYenilemeSaniye, "30", "Dinamik karekodun yenilenme süresi (saniye)."),
        (GunlukUcret, "1375", "Öğrenciye ödenen günlük ücret (TL). Aylık dökümde ücret = ücretli gün × günlük ücret."),
        (IzinliGunUcretli, "0", "Onaylı izinli günler ücrete dahil edilsin mi? (1 = evet, 0 = hayır)"),
    };
}

public class AyarServisi
{
    private readonly AppDbContext _db;
    private Dictionary<string, string>? _onbellek;

    public AyarServisi(AppDbContext db) => _db = db;

    private async Task<Dictionary<string, string>> TumuAsync()
    {
        if (_onbellek != null) return _onbellek;
        _onbellek = await _db.SistemAyarlari.AsNoTracking().ToDictionaryAsync(a => a.Anahtar, a => a.Deger);
        return _onbellek;
    }

    public async Task<int> IntAsync(string anahtar)
    {
        var tum = await TumuAsync();
        if (tum.TryGetValue(anahtar, out var d) && int.TryParse(d, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v))
            return v;
        var vars = AyarAnahtar.Varsayilanlar.FirstOrDefault(x => x.Anahtar == anahtar);
        return int.TryParse(vars.Deger, out var v2) ? v2 : 0;
    }

    public async Task<bool> BoolAsync(string anahtar) => await IntAsync(anahtar) == 1;

    public void Temizle() => _onbellek = null;

    public async Task<int> DakikaAsync(Dilim dilim) =>
        dilim == Dilim.TamGun ? await IntAsync(AyarAnahtar.TamGunDakika) : await IntAsync(AyarAnahtar.YarimGunDakika);
}

public class DenetimServisi
{
    private readonly AppDbContext _db;
    private readonly IHttpContextAccessor _http;

    public DenetimServisi(AppDbContext db, IHttpContextAccessor http)
    {
        _db = db;
        _http = http;
    }

    /// <summary>Kritik işlemi kaydeder. Detayda T.C./IBAN gibi değerler yazılmaz.</summary>
    public async Task YazAsync(string islem, string? varlik = null, object? varlikId = null, string? detay = null, bool kaydet = true)
    {
        var ctx = _http.HttpContext;
        var kullanici = ctx?.User;
        _db.DenetimKayitlari.Add(new DenetimKaydi
        {
            KullaniciId = kullanici?.Identity?.IsAuthenticated == true ? (int?)kullanici.KullaniciId() : null,
            KullaniciAdi = kullanici?.Identity?.Name,
            Islem = islem,
            Varlik = varlik,
            VarlikId = varlikId?.ToString(),
            Detay = detay != null && detay.Length > 1000 ? detay[..1000] : detay,
            IpAdresi = ctx?.Connection.RemoteIpAddress?.ToString(),
            Zaman = Saat.Simdi
        });
        if (kaydet) await _db.SaveChangesAsync();
    }
}

public class BildirimServisi
{
    private readonly AppDbContext _db;
    public BildirimServisi(AppDbContext db) => _db = db;

    /// <summary>Bildirimleri ekler; SaveChanges çağıran işleme bırakılır.</summary>
    public void Ekle(IEnumerable<int> alicilar, string baslik, string? mesaj = null, string? baglanti = null)
    {
        foreach (var id in alicilar.Distinct())
        {
            _db.Bildirimler.Add(new Bildirim
            {
                AliciId = id,
                Baslik = baslik,
                Mesaj = mesaj,
                Baglanti = baglanti,
                Zaman = Saat.Simdi
            });
        }
    }

    public void Ekle(int alici, string baslik, string? mesaj = null, string? baglanti = null) =>
        Ekle(new[] { alici }, baslik, mesaj, baglanti);

    public Task<List<int>> DekanlikKullanicilariAsync() =>
        _db.Kullanicilar.Where(k => k.Rol == Rol.Dekanlik && k.Aktif).Select(k => k.Id).ToListAsync();

    public Task<List<int>> BolumBaskanlariAsync(int bolumId) =>
        _db.Kullanicilar.Where(k => k.Rol == Rol.BolumBaskani && k.Aktif && k.BolumId == bolumId).Select(k => k.Id).ToListAsync();

    public Task<int> OkunmamisSayisiAsync(int kullaniciId) =>
        _db.Bildirimler.CountAsync(b => b.AliciId == kullaniciId && !b.Okundu);
}
