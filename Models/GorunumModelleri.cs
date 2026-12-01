using System.ComponentModel.DataAnnotations;
using IskurOtomasyon.Services;

namespace IskurOtomasyon.Models;

// ------------------------- HESAP -------------------------

public class GirisModel
{
    [Required(ErrorMessage = "Kullanıcı adı zorunludur.")]
    [Display(Name = "Öğrenci No / Kullanıcı Adı")]
    public string KullaniciAdi { get; set; } = "";

    [Required(ErrorMessage = "Şifre zorunludur.")]
    [DataType(DataType.Password)]
    [Display(Name = "Şifre")]
    public string Sifre { get; set; } = "";

    public string? DonusAdresi { get; set; }
}

public class IlkKayitModel
{
    [Required(ErrorMessage = "Öğrenci numarası zorunludur.")]
    [Display(Name = "Öğrenci Numarası")]
    public string OgrenciNo { get; set; } = "";

    [Required(ErrorMessage = "Soyadı zorunludur.")]
    [Display(Name = "Soyadı")]
    public string Soyad { get; set; } = "";

    [Required(ErrorMessage = "Şifre zorunludur.")]
    [DataType(DataType.Password)]
    [StringLength(64, MinimumLength = 8, ErrorMessage = "Şifre en az 8 karakter olmalıdır.")]
    public string Sifre { get; set; } = "";

    [Required(ErrorMessage = "Şifre tekrarı zorunludur.")]
    [DataType(DataType.Password)]
    [Compare(nameof(Sifre), ErrorMessage = "Şifreler eşleşmiyor.")]
    public string SifreTekrar { get; set; } = "";

    [Range(typeof(bool), "true", "true", ErrorMessage = "Kişisel verilerin işlenmesine ilişkin aydınlatma metnini onaylamalısınız.")]
    public bool KvkkOnay { get; set; }
}

public class SifreDegistirModel
{
    [Required(ErrorMessage = "Mevcut şifre zorunludur."), DataType(DataType.Password)]
    public string MevcutSifre { get; set; } = "";

    [Required(ErrorMessage = "Yeni şifre zorunludur."), DataType(DataType.Password)]
    [StringLength(64, MinimumLength = 8, ErrorMessage = "Şifre en az 8 karakter olmalıdır.")]
    public string YeniSifre { get; set; } = "";

    [Required(ErrorMessage = "Şifre tekrarı zorunludur."), DataType(DataType.Password)]
    [Compare(nameof(YeniSifre), ErrorMessage = "Şifreler eşleşmiyor.")]
    public string YeniSifreTekrar { get; set; } = "";
}

// ------------------------- ÖĞRENCİ -------------------------

public class ProfilModel
{
    public string OgrenciNo { get; set; } = "";
    public string AdSoyad { get; set; } = "";
    public string Bolum { get; set; } = "";
    public bool TcKilitli { get; set; }

    [Required(ErrorMessage = "T.C. kimlik numarası zorunludur.")]
    [Display(Name = "T.C. Kimlik No")]
    public string? TcKimlikNo { get; set; }

    [Required(ErrorMessage = "IBAN zorunludur.")]
    [Display(Name = "IBAN")]
    public string? Iban { get; set; }

    [Required(ErrorMessage = "E-posta zorunludur.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta girin.")]
    [Display(Name = "E-posta")]
    public string? Eposta { get; set; }

    [Required(ErrorMessage = "Cep telefonu zorunludur.")]
    [Display(Name = "Cep Telefonu")]
    public string? Telefon { get; set; }
}

public class OgrenciPanelModel
{
    public Katilim Katilim { get; set; } = null!;
    public string? Birim { get; set; }
    public string? Danisman { get; set; }
    public AylikOzet BuAy { get; set; } = new();
    public IzinBakiye Izin { get; set; } = new();
    public PlanDurumu? SonrakiAyPlan { get; set; }
    public int SonrakiAy { get; set; }
    public int SonrakiYil { get; set; }
    public PlanGunu? BugunPlan { get; set; }
    public DevamKaydi? BugunDevam { get; set; }
    public bool BugunIzinli { get; set; }
    public List<Gorev> AcikGorevler { get; set; } = new();
    public List<Bildirim> SonBildirimler { get; set; } = new();
    public int Devamsizlik { get; set; }
    public List<HaftaGunuOzeti> BuHafta { get; set; } = new();
    public int BekleyenIzinTalebi { get; set; }
    public int OkunmamisBildirim { get; set; }
    public int TamamlananGorev { get; set; }
    public int ToplamGorev { get; set; }
    public bool DersBeyaniVar { get; set; }
}

public class HaftaGunuOzeti
{
    public DateTime Tarih { get; set; }
    public GunDurumu? Durum { get; set; }
    public string? Tatil { get; set; }
}

public class PlanSayfasiModel
{
    public Katilim Katilim { get; set; } = null!;
    public int Yil { get; set; }
    public int Ay { get; set; }
    public AylikPlan? Plan { get; set; }
    public List<TakvimGunu> Takvim { get; set; } = new();
    public bool Duzenlenebilir { get; set; }
    public string? KilitNedeni { get; set; }
    public int HaftalikEnAz { get; set; }
    public int HaftalikEnFazla { get; set; }
    public AylikOzet? Ozet { get; set; }
    public List<PlanGecmisi> Gecmis { get; set; } = new();
    public List<string> Hatalar { get; set; } = new();
    public List<string> Uyarilar { get; set; } = new();
    public string? OgrenciNotu { get; set; }
    /// <summary>Yönetici görünümü (salt okunur + onay işlemleri)</summary>
    public bool YoneticiGorunumu { get; set; }
}

public class IzinFormModel
{
    [Required(ErrorMessage = "Başlangıç tarihi zorunludur.")]
    public DateTime? Baslangic { get; set; }
    [Required(ErrorMessage = "Bitiş tarihi zorunludur.")]
    public DateTime? Bitis { get; set; }
    public IzinTuru Tur { get; set; } = IzinTuru.Mazeret;
    [Required(ErrorMessage = "Gerekçe zorunludur."), StringLength(300)]
    public string Gerekce { get; set; } = "";
    [StringLength(1000)]
    public string? Aciklama { get; set; }
    public IFormFile? Belge { get; set; }
}

public class IzinSayfasiModel
{
    public Katilim Katilim { get; set; } = null!;
    public IzinBakiye Bakiye { get; set; } = new();
    public List<IzinTalebi> Talepler { get; set; } = new();
    public List<IzinHareketi> Hareketler { get; set; } = new();
    public IzinFormModel Form { get; set; } = new();
    public bool SaglikRaporuKotadanDuser { get; set; }
}

public class GecmisSatiri
{
    public Katilim Katilim { get; set; } = null!;
    public AylikOzet Ozet { get; set; } = new();
}

// ------------------------- YÖNETİM -------------------------

public class KayitFiltre
{
    public int? DonemId { get; set; }
    public int? BolumId { get; set; }
    public int? BirimId { get; set; }
    public int? DanismanId { get; set; }
    public KatilimDurumu? Durum { get; set; }
    public string? Arama { get; set; }
    public bool? DanismansizOlanlar { get; set; }
    /// <summary>1 = Pazartesi ... 5 = Cuma; bu ay o hafta gününde çalışan öğrenciler</summary>
    public int? CalismaGunu { get; set; }
    /// <summary>Program başlangıcı bu tarihten sonra olanlar</summary>
    public DateTime? BaslangicEnErken { get; set; }
    /// <summary>Program bitişi bu tarihten önce olanlar</summary>
    public DateTime? BitisEnGec { get; set; }
    public int Sayfa { get; set; } = 1;
}

public class KayitSatiri
{
    public int KatilimId { get; set; }
    public string OgrenciNo { get; set; } = "";
    public string AdSoyad { get; set; } = "";
    public string Bolum { get; set; } = "";
    public string Donem { get; set; } = "";
    public string? Birim { get; set; }
    public string? Danisman { get; set; }
    public KatilimDurumu Durum { get; set; }
    public bool ProfilTamam { get; set; }
    public bool HesapVar { get; set; }
    public decimal KalanIzin { get; set; }
    public int Devamsizlik { get; set; }
}

public class KayitListeModel
{
    public KayitFiltre Filtre { get; set; } = new();
    public List<KayitSatiri> Satirlar { get; set; } = new();
    public int Toplam { get; set; }
    public int SayfaBoyutu { get; set; } = 25;
    public int SayfaSayisi => Math.Max(1, (int)Math.Ceiling(Toplam / (double)SayfaBoyutu));
}

public class KayitDetayModel
{
    public Katilim Katilim { get; set; } = null!;
    public Ogrenci Ogrenci => Katilim.Ogrenci;
    public bool HassasGorunur { get; set; }
    public Rol Rol { get; set; }
    public int Yil { get; set; }
    public int Ay { get; set; }
    public string Sekme { get; set; } = "genel";

    public List<BirimAtama> BirimGecmisi { get; set; } = new();
    public List<DanismanAtama> DanismanGecmisi { get; set; } = new();
    public AylikOzet AyOzet { get; set; } = new();
    public List<TakvimGunu> Takvim { get; set; } = new();
    public List<AylikPlan> Planlar { get; set; } = new();
    public IzinBakiye Izin { get; set; } = new();
    public int Devamsizlik { get; set; }
    public List<IzinTalebi> Izinler { get; set; } = new();
    public List<IzinHareketi> IzinHareketleri { get; set; } = new();
    public List<DevamDuzeltme> Duzeltmeler { get; set; } = new();
    public List<Gorev> Gorevler { get; set; } = new();
    public List<DanismanNotu> Notlar { get; set; } = new();
    public List<DevamsizlikBildirimi> Bildirimler { get; set; } = new();
    public List<IlisikKesmeKaydi> IlisikKayitlari { get; set; } = new();
    public List<Katilim> DigerKatilimlar { get; set; } = new();
    public List<DersBeyani> Dersler { get; set; } = new();

    public List<Birim> Birimler { get; set; } = new();
    public List<Kullanici> Danismanlar { get; set; } = new();
}

public class DekanlikPanelModel
{
    public int AktifOgrenci { get; set; }
    public int ProfilEksik { get; set; }
    public int BirimsizOgrenci { get; set; }
    public int DanismansizOgrenci { get; set; }
    public int BekleyenIzin { get; set; }
    public int OnayBekleyenPlan { get; set; }
    public int BugunPlanli { get; set; }
    public int BugunGelen { get; set; }
    public int IletilenBildirim { get; set; }
    public int AcikIlisik { get; set; }
    public List<UyariSatiri> Uyarilar { get; set; } = new();
    public List<IzinTalebi> SonIzinler { get; set; } = new();
    public AylikOzet? FakulteAyOzet { get; set; }
    public List<(string Bolum, int Ogrenci, int Planlanan, int Gerceklesen)> BolumOzetleri { get; set; } = new();
}

public class GunlukDevamSatiri
{
    public int KatilimId { get; set; }
    public string OgrenciNo { get; set; } = "";
    public string AdSoyad { get; set; } = "";
    public string Bolum { get; set; } = "";
    public string? Birim { get; set; }
    public Dilim Dilim { get; set; }
    public int PlanDakika { get; set; }
    public DevamKaydi? Devam { get; set; }
    public bool Izinli { get; set; }
}

public class TopluEklemeSatiri
{
    public int Satir { get; set; }
    public string Ham { get; set; } = "";
    public string? OgrenciNo { get; set; }
    public string? AdSoyad { get; set; }
    public string Sonuc { get; set; } = "";
    public bool Basarili { get; set; }
}

public class SecimOgesi
{
    public int Id { get; set; }
    public string Ad { get; set; } = "";
}

public class TakvimGorunumModel
{
    public List<TakvimGunu> Gunler { get; set; } = new();
    public bool Duzenlenebilir { get; set; }
    public int HaftalikEnAz { get; set; } = 1;
    public int HaftalikEnFazla { get; set; } = 3;
    public bool DevamGoster { get; set; } = true;
    /// <summary>Öğrenci görünümünde planlı ileri günlerde "İzin al" bağlantısı gösterilir.</summary>
    public bool IzinBaglantisi { get; set; }
}

public class SayfalamaModel
{
    public int Sayfa { get; set; }
    public int SayfaSayisi { get; set; }
}
