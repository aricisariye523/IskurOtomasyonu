using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace IskurOtomasyon.Models;

// =====================================================================
//  KULLANICI, YETKİ VE ORGANİZASYON
// =====================================================================

public class Kullanici
{
    public int Id { get; set; }

    /// <summary>Öğrenci için öğrenci no, personel için sicil no / kurumsal e-posta.</summary>
    [Required, StringLength(100)]
    public string KullaniciAdi { get; set; } = "";

    [Required, StringLength(300)]
    public string SifreHash { get; set; } = "";

    [Required, StringLength(150)]
    public string AdSoyad { get; set; } = "";

    [StringLength(30)]
    public string? Unvan { get; set; }

    [StringLength(150)]
    public string? Eposta { get; set; }

    public Rol Rol { get; set; }

    /// <summary>Bölüm başkanı ve danışmanların bağlı olduğu bölüm.</summary>
    public int? BolumId { get; set; }
    public Bolum? Bolum { get; set; }

    public bool Aktif { get; set; } = true;
    public bool SifreDegistirmeli { get; set; }
    public int HataliGirisSayisi { get; set; }
    public DateTime? KilitBitis { get; set; }
    public DateTime? SonGiris { get; set; }
    public DateTime OlusturmaTarihi { get; set; } = DateTime.Now;

    [NotMapped]
    public string GorunenAd => string.IsNullOrWhiteSpace(Unvan) ? AdSoyad : $"{Unvan} {AdSoyad}";
}

public class Bolum
{
    public int Id { get; set; }
    [Required, StringLength(20)] public string Kod { get; set; } = "";
    [Required, StringLength(150)] public string Ad { get; set; } = "";
    public bool Aktif { get; set; } = true;
}

/// <summary>Öğrencinin fiilen çalıştığı birim (Dekanlık, Bilgi İşlem, laboratuvar...).</summary>
public class Birim
{
    public int Id { get; set; }
    [Required, StringLength(20)] public string Kod { get; set; } = "";
    [Required, StringLength(150)] public string Ad { get; set; } = "";
    [StringLength(200)] public string? Konum { get; set; }
    /// <summary>Birim bir bölüme bağlıysa (ör. Bilgisayar Müh. Laboratuvarı) bölüm başkanı da görür.</summary>
    public int? BolumId { get; set; }
    public Bolum? Bolum { get; set; }
    public bool Aktif { get; set; } = true;
}

// =====================================================================
//  ÖĞRENCİ, PROGRAM DÖNEMİ VE KATILIM
// =====================================================================

public class Ogrenci
{
    public int Id { get; set; }

    public int? KullaniciId { get; set; }
    public Kullanici? Kullanici { get; set; }

    [Required, StringLength(20)] public string OgrenciNo { get; set; } = "";
    [Required, StringLength(75)] public string Ad { get; set; } = "";
    [Required, StringLength(75)] public string Soyad { get; set; } = "";

    [StringLength(11)] public string? TcKimlikNo { get; set; }
    [StringLength(34)] public string? Iban { get; set; }
    [StringLength(150)] public string? Eposta { get; set; }
    [StringLength(20)] public string? Telefon { get; set; }

    public int BolumId { get; set; }
    public Bolum Bolum { get; set; } = null!;

    public bool ProfilTamam { get; set; }
    public DateTime OlusturmaTarihi { get; set; } = DateTime.Now;
    public DateTime? GuncellemeTarihi { get; set; }

    public List<Katilim> Katilimlar { get; set; } = new();

    [NotMapped] public string AdSoyad => $"{Ad} {Soyad}";
}

/// <summary>İŞKUR program dönemi (ör. 2026-2027 Güz-Bahar).</summary>
public class ProgramDonemi
{
    public int Id { get; set; }
    [Required, StringLength(100)] public string Ad { get; set; } = "";
    [Column(TypeName = "date")] public DateTime BaslangicTarihi { get; set; }
    [Column(TypeName = "date")] public DateTime BitisTarihi { get; set; }
    public bool Aktif { get; set; } = true;
}

/// <summary>Öğrencinin bir dönemdeki program katılımı. Geçmiş dönemler korunur.</summary>
public class Katilim
{
    public int Id { get; set; }
    public int OgrenciId { get; set; }
    public Ogrenci Ogrenci { get; set; } = null!;
    public int DonemId { get; set; }
    public ProgramDonemi Donem { get; set; } = null!;

    public int KayitYili { get; set; }
    [Column(TypeName = "date")] public DateTime BaslangicTarihi { get; set; }
    [Column(TypeName = "date")] public DateTime? BitisTarihi { get; set; }

    public KatilimDurumu Durum { get; set; } = KatilimDurumu.Aktif;
    [StringLength(500)] public string? DurumGerekcesi { get; set; }
    public DateTime? DurumTarihi { get; set; }

    /// <summary>Toplam izin hakkı (gün). Varsayılan sistem ayarından gelir, öğrenci bazında değiştirilebilir.</summary>
    [Column(TypeName = "decimal(5,1)")]
    public decimal IzinHakki { get; set; } = 10;

    public DateTime OlusturmaTarihi { get; set; } = DateTime.Now;

    public List<BirimAtama> BirimAtamalari { get; set; } = new();
    public List<DanismanAtama> DanismanAtamalari { get; set; } = new();
}

/// <summary>Öğrencinin çalıştığı birim ataması (tarihçeli, üzerine yazılmaz).</summary>
public class BirimAtama
{
    public int Id { get; set; }
    public int KatilimId { get; set; }
    public Katilim Katilim { get; set; } = null!;
    public int BirimId { get; set; }
    public Birim Birim { get; set; } = null!;
    [Column(TypeName = "date")] public DateTime BaslangicTarihi { get; set; }
    [Column(TypeName = "date")] public DateTime? BitisTarihi { get; set; }
    public int AtayanId { get; set; }
    public Kullanici Atayan { get; set; } = null!;
    [StringLength(300)] public string? Aciklama { get; set; }
    public DateTime KayitZamani { get; set; } = DateTime.Now;
}

/// <summary>Danışman ataması (tarihçeli). Danışman değişince eski kayıt kapanır, silinmez.</summary>
public class DanismanAtama
{
    public int Id { get; set; }
    public int KatilimId { get; set; }
    public Katilim Katilim { get; set; } = null!;
    public int DanismanId { get; set; }
    public Kullanici Danisman { get; set; } = null!;
    [Column(TypeName = "date")] public DateTime BaslangicTarihi { get; set; }
    [Column(TypeName = "date")] public DateTime? BitisTarihi { get; set; }
    public int AtayanId { get; set; }
    public Kullanici Atayan { get; set; } = null!;
    public DateTime KayitZamani { get; set; } = DateTime.Now;
}

// =====================================================================
//  TAKVİM, DERS BEYANI VE AYLIK PLAN
// =====================================================================

public class ResmiTatil
{
    public int Id { get; set; }
    [Column(TypeName = "date")] public DateTime Tarih { get; set; }
    [Required, StringLength(100)] public string Ad { get; set; } = "";
    /// <summary>Arife gibi yarım gün tatillerde yalnızca öğleden önce çalışılabilir.</summary>
    public bool YarimGun { get; set; }
}

/// <summary>Vize / final dönemleri. Bu haftalarda haftalık en az 1 gün kuralı aranmaz.</summary>
public class SinavDonemi
{
    public int Id { get; set; }
    [Required, StringLength(100)] public string Ad { get; set; } = "";
    [Column(TypeName = "date")] public DateTime BaslangicTarihi { get; set; }
    [Column(TypeName = "date")] public DateTime BitisTarihi { get; set; }
}

/// <summary>Öğrencinin beyan ettiği haftalık ders programı.</summary>
public class DersBeyani
{
    public int Id { get; set; }
    public int KatilimId { get; set; }
    public Katilim Katilim { get; set; } = null!;
    /// <summary>1 = Pazartesi ... 5 = Cuma</summary>
    public int HaftaGunu { get; set; }
    public Dilim Dilim { get; set; }
    [StringLength(150)] public string? DersAdi { get; set; }
    public DateTime BeyanZamani { get; set; } = DateTime.Now;
}

public class AylikPlan
{
    public int Id { get; set; }
    public int KatilimId { get; set; }
    public Katilim Katilim { get; set; } = null!;
    public int Yil { get; set; }
    public int Ay { get; set; }
    public PlanDurumu Durum { get; set; } = PlanDurumu.Taslak;
    [StringLength(1000)] public string? OgrenciNotu { get; set; }
    [StringLength(1000)] public string? YoneticiNotu { get; set; }
    public DateTime OlusturmaZamani { get; set; } = DateTime.Now;
    public DateTime SonDegisiklikZamani { get; set; } = DateTime.Now;
    public DateTime? GonderimZamani { get; set; }
    public DateTime? OnayZamani { get; set; }
    public int? OnaylayanId { get; set; }
    public Kullanici? Onaylayan { get; set; }
    public int Surum { get; set; } = 1;

    public List<PlanGunu> Gunler { get; set; } = new();
}

public class PlanGunu
{
    public int Id { get; set; }
    public int PlanId { get; set; }
    public AylikPlan Plan { get; set; } = null!;
    [Column(TypeName = "date")] public DateTime Tarih { get; set; }
    public Dilim Dilim { get; set; }
    public int PlanlananDakika { get; set; }
    /// <summary>Ders olan/uygun olmayan gün seçildiyse öğrencinin açıklaması.</summary>
    [StringLength(500)] public string? Aciklama { get; set; }
}

/// <summary>Plan üzerinde yapılan her kaydet/gönder/onay işleminin değişmez kaydı.</summary>
public class PlanGecmisi
{
    public int Id { get; set; }
    public int PlanId { get; set; }
    public AylikPlan Plan { get; set; } = null!;
    public int Surum { get; set; }
    [Required, StringLength(50)] public string Islem { get; set; } = "";
    /// <summary>O anki günlerin özeti: "03.11 Tam; 05.11 ÖÖ ..."</summary>
    public string? GunlerOzeti { get; set; }
    [StringLength(1000)] public string? Not { get; set; }
    public int KullaniciId { get; set; }
    public Kullanici Kullanici { get; set; } = null!;
    public DateTime Zaman { get; set; } = DateTime.Now;
}

// =====================================================================
//  İZİN
// =====================================================================

public class IzinTalebi
{
    public int Id { get; set; }
    public int KatilimId { get; set; }
    public Katilim Katilim { get; set; } = null!;
    [Column(TypeName = "date")] public DateTime BaslangicTarihi { get; set; }
    [Column(TypeName = "date")] public DateTime BitisTarihi { get; set; }
    public IzinTuru Tur { get; set; }
    [Required, StringLength(300)] public string Gerekce { get; set; } = "";
    [StringLength(1000)] public string? Aciklama { get; set; }
    [StringLength(260)] public string? BelgeDosyaAdi { get; set; }
    [StringLength(260)] public string? BelgeDepoAdi { get; set; }

    /// <summary>Aralıktaki planlı çalışma günlerinin gün karşılığı (yarım gün = 0,5).</summary>
    [Column(TypeName = "decimal(5,1)")] public decimal GunSayisi { get; set; }
    public int SaatKarsiligiDakika { get; set; }
    public bool KotadanDuser { get; set; } = true;

    public DateTime BasvuruTarihi { get; set; } = DateTime.Now;
    public IzinDurumu Durum { get; set; } = IzinDurumu.Bekliyor;
    public int? KararVerenId { get; set; }
    public Kullanici? KararVeren { get; set; }
    public DateTime? KararTarihi { get; set; }
    [StringLength(500)] public string? KararNotu { get; set; }
}

/// <summary>İzin defteri: kullanım, iade ve kota değişiklikleri. Bakiye buradan hesaplanır.</summary>
public class IzinHareketi
{
    public int Id { get; set; }
    public int KatilimId { get; set; }
    public Katilim Katilim { get; set; } = null!;
    public int? IzinTalebiId { get; set; }
    public IzinTalebi? IzinTalebi { get; set; }
    public IzinHareketTuru Tur { get; set; }
    [Column(TypeName = "decimal(5,1)")] public decimal Gun { get; set; }
    [Column(TypeName = "decimal(5,1)")] public decimal? EskiKota { get; set; }
    [Column(TypeName = "decimal(5,1)")] public decimal? YeniKota { get; set; }
    [StringLength(500)] public string? Aciklama { get; set; }
    public int KullaniciId { get; set; }
    public Kullanici Kullanici { get; set; } = null!;
    public DateTime Zaman { get; set; } = DateTime.Now;
}

// =====================================================================
//  KAREKOD VE DEVAM
// =====================================================================

/// <summary>Yetkilinin açtığı karekod oturumu. Kod her 30 sn'de HMAC ile yeniden üretilir, veritabanına yazılmaz.</summary>
public class KarekodOturumu
{
    public int Id { get; set; }
    [Required, StringLength(150)] public string Ad { get; set; } = "";
    public int? BirimId { get; set; }
    public Birim? Birim { get; set; }
    public DateTime BaslangicZamani { get; set; }
    public DateTime BitisZamani { get; set; }
    [Required, StringLength(64)] public string GizliAnahtar { get; set; } = "";
    public bool Aktif { get; set; } = true;
    public int OlusturanId { get; set; }
    public Kullanici Olusturan { get; set; } = null!;
    public DateTime OlusturmaZamani { get; set; } = DateTime.Now;
}

/// <summary>Bir öğrencinin bir gündeki devam kaydı. Öğrenci + tarih benzersizdir.</summary>
public class DevamKaydi
{
    public int Id { get; set; }
    public int KatilimId { get; set; }
    public Katilim Katilim { get; set; } = null!;
    [Column(TypeName = "date")] public DateTime Tarih { get; set; }
    public DevamDurumu Durum { get; set; }
    public DevamKaynagi Kaynak { get; set; }
    public DateTime? OkutmaZamani { get; set; }
    public int GerceklesenDakika { get; set; }
    public int? KarekodOturumuId { get; set; }
    public KarekodOturumu? KarekodOturumu { get; set; }
    [StringLength(500)] public string? Aciklama { get; set; }
    public int? KaydedenId { get; set; }
    public Kullanici? Kaydeden { get; set; }
    public DateTime KayitZamani { get; set; } = DateTime.Now;
}

/// <summary>Hatalı devam kayıtlarının düzeltme geçmişi (gerekçe ve işlemi yapan zorunlu).</summary>
public class DevamDuzeltme
{
    public int Id { get; set; }
    public int KatilimId { get; set; }
    public Katilim Katilim { get; set; } = null!;
    [Column(TypeName = "date")] public DateTime Tarih { get; set; }
    [StringLength(30)] public string? EskiDurum { get; set; }
    [StringLength(30)] public string? YeniDurum { get; set; }
    public int? EskiDakika { get; set; }
    public int? YeniDakika { get; set; }
    [Required, StringLength(500)] public string Gerekce { get; set; } = "";
    public int KullaniciId { get; set; }
    public Kullanici Kullanici { get; set; } = null!;
    public DateTime Zaman { get; set; } = DateTime.Now;
}

// =====================================================================
//  GÖREV, DEĞERLENDİRME, DEVAMSIZLIK BİLDİRİMİ, İLİŞİK KESME
// =====================================================================

public class Gorev
{
    public int Id { get; set; }
    public int KatilimId { get; set; }
    public Katilim Katilim { get; set; } = null!;
    public int DanismanId { get; set; }
    public Kullanici Danisman { get; set; } = null!;
    [Required, StringLength(200)] public string Baslik { get; set; } = "";
    [StringLength(2000)] public string? Aciklama { get; set; }
    [Column(TypeName = "date")] public DateTime AtanmaTarihi { get; set; }
    [Column(TypeName = "date")] public DateTime? HedefTarih { get; set; }
    public GorevDurumu Durum { get; set; } = GorevDurumu.Atandi;
    public DateTime? DurumTarihi { get; set; }
    public DateTime OlusturmaZamani { get; set; } = DateTime.Now;
    public List<GorevGecmisi> Gecmis { get; set; } = new();
}

public class GorevGecmisi
{
    public int Id { get; set; }
    public int GorevId { get; set; }
    public Gorev Gorev { get; set; } = null!;
    public GorevDurumu? EskiDurum { get; set; }
    public GorevDurumu YeniDurum { get; set; }
    [StringLength(1000)] public string? Not { get; set; }
    public int KullaniciId { get; set; }
    public Kullanici Kullanici { get; set; } = null!;
    public DateTime Zaman { get; set; } = DateTime.Now;
}

/// <summary>Danışmanın öğrenci hakkındaki tarihli açıklama/değerlendirme notu.</summary>
public class DanismanNotu
{
    public int Id { get; set; }
    public int KatilimId { get; set; }
    public Katilim Katilim { get; set; } = null!;
    public int YazanId { get; set; }
    public Kullanici Yazan { get; set; } = null!;
    public int? GorevId { get; set; }
    public Gorev? Gorev { get; set; }
    [Required, StringLength(2000)] public string Not { get; set; } = "";
    public DateTime Zaman { get; set; } = DateTime.Now;
}

/// <summary>Danışmanın bölüm başkanına ilettiği devamsızlık/devam sorunu bildirimi.</summary>
public class DevamsizlikBildirimi
{
    public int Id { get; set; }
    public int KatilimId { get; set; }
    public Katilim Katilim { get; set; } = null!;
    [Column(TypeName = "date")] public DateTime Tarih { get; set; }
    [Required, StringLength(1000)] public string Aciklama { get; set; } = "";
    public int BildirenId { get; set; }
    public Kullanici Bildiren { get; set; } = null!;
    public DateTime BildirimZamani { get; set; } = DateTime.Now;
    public BildirimDurumu Durum { get; set; } = BildirimDurumu.Yeni;
    [StringLength(1000)] public string? BolumNotu { get; set; }
    public int? IslemYapanId { get; set; }
    public Kullanici? IslemYapan { get; set; }
    public DateTime? IslemZamani { get; set; }
}

public class IlisikKesmeKaydi
{
    public int Id { get; set; }
    public int KatilimId { get; set; }
    public Katilim Katilim { get; set; } = null!;
    [Required, StringLength(1000)] public string Gerekce { get; set; } = "";
    public IlisikDurumu Durum { get; set; } = IlisikDurumu.Inceleniyor;
    public int BaslatanId { get; set; }
    public Kullanici Baslatan { get; set; } = null!;
    public DateTime BaslatmaZamani { get; set; } = DateTime.Now;
    [StringLength(1000)] public string? KararNotu { get; set; }
    public int? KararVerenId { get; set; }
    public Kullanici? KararVeren { get; set; }
    public DateTime? KararZamani { get; set; }
}

// =====================================================================
//  SİSTEM: BİLDİRİM, AYAR, DENETİM
// =====================================================================

public class Bildirim
{
    public int Id { get; set; }
    public int AliciId { get; set; }
    public Kullanici Alici { get; set; } = null!;
    [Required, StringLength(150)] public string Baslik { get; set; } = "";
    [StringLength(1000)] public string? Mesaj { get; set; }
    [StringLength(300)] public string? Baglanti { get; set; }
    public bool Okundu { get; set; }
    public DateTime Zaman { get; set; } = DateTime.Now;
}

/// <summary>Kod değiştirmeden güncellenebilen parametreler (izin hakkı, sınırlar...).</summary>
public class SistemAyari
{
    [Key, StringLength(60)] public string Anahtar { get; set; } = "";
    [Required, StringLength(200)] public string Deger { get; set; } = "";
    [StringLength(300)] public string? Aciklama { get; set; }
    public DateTime? GuncellemeZamani { get; set; }
}

public class DenetimKaydi
{
    public long Id { get; set; }
    public int? KullaniciId { get; set; }
    [StringLength(100)] public string? KullaniciAdi { get; set; }
    [Required, StringLength(80)] public string Islem { get; set; } = "";
    [StringLength(60)] public string? Varlik { get; set; }
    [StringLength(60)] public string? VarlikId { get; set; }
    [StringLength(1000)] public string? Detay { get; set; }
    [StringLength(64)] public string? IpAdresi { get; set; }
    public DateTime Zaman { get; set; } = DateTime.Now;
}
