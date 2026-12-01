using System.Security.Cryptography;
using System.Text;
using IskurOtomasyon.Data;
using IskurOtomasyon.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyon.Services;

/// <summary>
/// Dinamik karekod: Oturumun gizli anahtarı ile her periyotta (varsayılan 30 sn) HMAC-SHA256
/// üzerinden 6 haneli kod üretilir. Kod veritabanına yazılmaz, paylaşılsa bile süre sonunda geçersizdir.
/// Okutma gecikmesi için yalnızca bir önceki periyot da kabul edilir.
/// </summary>
public class KarekodServisi
{
    private readonly AyarServisi _ayar;
    public KarekodServisi(AyarServisi ayar) => _ayar = ayar;

    public static string YeniAnahtar() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    private static string Hesapla(string anahtar, long adim)
    {
        using var h = new HMACSHA256(Encoding.UTF8.GetBytes(anahtar));
        var hash = h.ComputeHash(BitConverter.GetBytes(adim));
        int ofset = hash[^1] & 0x0F;
        int sayi = ((hash[ofset] & 0x7F) << 24) | (hash[ofset + 1] << 16) | (hash[ofset + 2] << 8) | hash[ofset + 3];
        return (sayi % 1_000_000).ToString("D6");
    }

    public async Task<int> PeriyotAsync()
    {
        int p = await _ayar.IntAsync(AyarAnahtar.KarekodYenilemeSaniye);
        return p is >= 10 and <= 120 ? p : 30;
    }

    public async Task<(string Kod, int KalanSaniye, int Periyot)> GuncelKodAsync(KarekodOturumu o)
    {
        int periyot = await PeriyotAsync();
        long simdi = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        long adim = simdi / periyot;
        int kalan = (int)(periyot - simdi % periyot);
        return (Hesapla(o.GizliAnahtar, adim), kalan, periyot);
    }

    public async Task<bool> KodGecerliMiAsync(KarekodOturumu o, string? kod)
    {
        if (string.IsNullOrWhiteSpace(kod)) return false;
        kod = kod.Trim();
        int periyot = await PeriyotAsync();
        long adim = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / periyot;
        var simdiki = Hesapla(o.GizliAnahtar, adim);
        var onceki = Hesapla(o.GizliAnahtar, adim - 1);
        return SabitZamanliEsit(kod, simdiki) || SabitZamanliEsit(kod, onceki);
    }

    private static bool SabitZamanliEsit(string a, string b) =>
        a.Length == b.Length && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(a), Encoding.ASCII.GetBytes(b));
}

public class DevamServisi
{
    private readonly AppDbContext _db;
    private readonly KarekodServisi _karekod;
    private readonly DenetimServisi _denetim;
    private readonly ErisimServisi _erisim;

    public DevamServisi(AppDbContext db, KarekodServisi karekod, DenetimServisi denetim, ErisimServisi erisim)
    {
        _db = db; _karekod = karekod; _denetim = denetim; _erisim = erisim;
    }

    public Task<List<KarekodOturumu>> AktifOturumlarAsync()
    {
        var simdi = Saat.Simdi;
        return _db.KarekodOturumlari.Include(o => o.Birim)
            .Where(o => o.Aktif && o.BaslangicZamani <= simdi && o.BitisZamani >= simdi)
            .ToListAsync();
    }

    /// <summary>Öğrencinin karekod ile devam kaydı. Oturum, kod süresi, plan, izin, birim ve mükerrer kayıt kontrol edilir.</summary>
    public async Task<IslemSonucu> KarekodOkutAsync(int kullaniciId, int? oturumId, string? kod)
    {
        var k = await _erisim.OgrenciKatilimiAsync(kullaniciId);
        if (k == null) return IslemSonucu.Hata("Program kaydınız bulunamadı.");
        if (k.Durum != KatilimDurumu.Aktif) return IslemSonucu.Hata("Program katılımınız aktif olmadığı için devam kaydı oluşturulamaz.");

        var oturumlar = await AktifOturumlarAsync();
        if (oturumId.HasValue) oturumlar = oturumlar.Where(o => o.Id == oturumId.Value).ToList();
        if (oturumlar.Count == 0) return IslemSonucu.Hata("Şu anda açık bir karekod oturumu yok veya oturumun süresi doldu.");

        KarekodOturumu? oturum = null;
        foreach (var o in oturumlar)
        {
            if (await _karekod.KodGecerliMiAsync(o, kod)) { oturum = o; break; }
        }
        if (oturum == null) return IslemSonucu.Hata("Karekod geçersiz veya süresi dolmuş. Ekrandaki güncel kodu okutun.");

        var bugun = Saat.Bugun;
        var planGunu = await _db.PlanGunleri.AsNoTracking()
            .Where(g => g.Plan.KatilimId == k.Id && g.Tarih == bugun
                        && (g.Plan.Durum == PlanDurumu.Gonderildi || g.Plan.Durum == PlanDurumu.Onaylandi || g.Plan.Durum == PlanDurumu.DuzeltmeIstendi))
            .FirstOrDefaultAsync();
        if (planGunu == null) return IslemSonucu.Hata("Bugün çalışma planınızda yer almıyor. Devam kaydı yalnızca planlı günlerde alınır.");

        bool izinli = await _db.IzinTalepleri.AnyAsync(i => i.KatilimId == k.Id && i.Durum == IzinDurumu.Onaylandi && i.BaslangicTarihi <= bugun && i.BitisTarihi >= bugun);
        if (izinli) return IslemSonucu.Hata("Bugün için onaylı izniniz bulunuyor.");

        if (oturum.BirimId.HasValue)
        {
            var birim = await _erisim.AktifBirimAsync(k.Id);
            if (birim == null || birim.BirimId != oturum.BirimId.Value)
                return IslemSonucu.Hata($"Bu karekod {oturum.Birim?.Ad} birimi içindir; atandığınız birimin karekodunu okutun.");
        }

        var mevcut = await _db.DevamKayitlari.AsNoTracking().FirstOrDefaultAsync(d => d.KatilimId == k.Id && d.Tarih == bugun);
        if (mevcut != null)
            return IslemSonucu.Hata($"Bugün için devam kaydınız zaten var ({mevcut.Durum.Ad()}, {Bicim.TarihSaat(mevcut.OkutmaZamani ?? mevcut.KayitZamani)}).");

        var kayit = new DevamKaydi
        {
            KatilimId = k.Id,
            Tarih = bugun,
            Durum = DevamDurumu.Geldi,
            Kaynak = DevamKaynagi.Karekod,
            OkutmaZamani = Saat.Simdi,
            GerceklesenDakika = planGunu.PlanlananDakika,
            KarekodOturumuId = oturum.Id,
            KaydedenId = kullaniciId,
            KayitZamani = Saat.Simdi
        };
        _db.DevamKayitlari.Add(kayit);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return IslemSonucu.Hata("Bugün için devam kaydınız zaten oluşturulmuş.");
        }
        await _denetim.YazAsync("KarekodDevam", "DevamKaydi", kayit.Id, $"Oturum {oturum.Id}");
        return IslemSonucu.Tamam($"Devam kaydınız alındı: {Bicim.TarihSaat(kayit.OkutmaZamani)} • {planGunu.Dilim.Ad()}", kayit.Id);
    }

    /// <summary>Yetkili kullanıcının devam işlemesi/düzeltmesi. Eski ve yeni değer, gerekçe ve işlemi yapan saklanır.</summary>
    public async Task<IslemSonucu> DevamIsleAsync(int katilimId, DateTime tarih, DevamDurumu? yeniDurum, int? dakika, string gerekce, int kullaniciId, DevamKaynagi kaynak = DevamKaynagi.Manuel)
    {
        tarih = tarih.Date;
        if (string.IsNullOrWhiteSpace(gerekce)) return IslemSonucu.Hata("Devam düzeltmesi için gerekçe zorunludur.");
        if (tarih > Saat.Bugun) return IslemSonucu.Hata("İleri tarihli devam kaydı işlenemez.");
        if (dakika is < 0 or > 720) return IslemSonucu.Hata("Süre 0–720 dakika arasında olmalıdır.");

        var mevcut = await _db.DevamKayitlari.FirstOrDefaultAsync(d => d.KatilimId == katilimId && d.Tarih == tarih);
        var duzeltme = new DevamDuzeltme
        {
            KatilimId = katilimId,
            Tarih = tarih,
            EskiDurum = mevcut?.Durum.ToString(),
            EskiDakika = mevcut?.GerceklesenDakika,
            Gerekce = gerekce.Trim(),
            KullaniciId = kullaniciId,
            Zaman = Saat.Simdi
        };

        if (yeniDurum == null)
        {
            if (mevcut == null) return IslemSonucu.Hata("Silinecek devam kaydı yok.");
            _db.DevamKayitlari.Remove(mevcut);
            duzeltme.YeniDurum = "Kaldırıldı";
        }
        else
        {
            int planDakika = await _db.PlanGunleri.Where(g => g.Plan.KatilimId == katilimId && g.Tarih == tarih)
                .Select(g => (int?)g.PlanlananDakika).FirstOrDefaultAsync() ?? 0;
            int sure = yeniDurum == DevamDurumu.Geldi ? (dakika ?? (planDakika > 0 ? planDakika : 480)) : 0;
            if (mevcut == null)
            {
                mevcut = new DevamKaydi { KatilimId = katilimId, Tarih = tarih, KayitZamani = Saat.Simdi };
                _db.DevamKayitlari.Add(mevcut);
            }
            mevcut.Durum = yeniDurum.Value;
            mevcut.GerceklesenDakika = sure;
            mevcut.Kaynak = kaynak;
            mevcut.Aciklama = gerekce.Trim();
            mevcut.KaydedenId = kullaniciId;
            duzeltme.YeniDurum = yeniDurum.Value.ToString();
            duzeltme.YeniDakika = sure;
        }
        _db.DevamDuzeltmeleri.Add(duzeltme);
        await _denetim.YazAsync("DevamDuzeltme", "Katilim", katilimId, $"{tarih:dd.MM.yyyy} {duzeltme.EskiDurum} → {duzeltme.YeniDurum}: {gerekce}", kaydet: false);
        await _db.SaveChangesAsync();
        return IslemSonucu.Tamam("Devam kaydı güncellendi.");
    }
}
