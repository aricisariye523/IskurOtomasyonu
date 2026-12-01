namespace IskurOtomasyon.Models;

/// <summary>Uygulamadaki dört temel rol. Claim değeri enum adıdır.</summary>
public enum Rol
{
    Dekanlik = 1,      // Dekanlık ve Fakülte Sekreterliği
    BolumBaskani = 2,  // Bölüm Başkanı
    Danisman = 3,      // Danışman Öğretim Elemanı
    Ogrenci = 4
}

public static class Roller
{
    public const string Dekanlik = nameof(Rol.Dekanlik);
    public const string BolumBaskani = nameof(Rol.BolumBaskani);
    public const string Danisman = nameof(Rol.Danisman);
    public const string Ogrenci = nameof(Rol.Ogrenci);

    public const string Yonetim = Dekanlik + "," + BolumBaskani + "," + Danisman;
    public const string DekanlikVeBolum = Dekanlik + "," + BolumBaskani;
}

public enum KatilimDurumu { Aktif = 1, Pasif = 2, IlisikKesildi = 3, Tamamlandi = 4 }

public enum PlanDurumu { Taslak = 1, Gonderildi = 2, Onaylandi = 3, DuzeltmeIstendi = 4 }

public enum Dilim { TamGun = 1, Sabah = 2, OgledenSonra = 3 }

public enum IzinTuru { Mazeret = 1, SaglikRaporu = 2, Idari = 3, Diger = 4 }

public enum IzinDurumu { Bekliyor = 1, Onaylandi = 2, Reddedildi = 3, IptalEdildi = 4 }

public enum IzinHareketTuru { Kullanim = 1, Iade = 2, KotaDegisikligi = 3 }

public enum DevamDurumu { Geldi = 1, Gelmedi = 2, Izinli = 3 }

public enum DevamKaynagi { Karekod = 1, Manuel = 2, ImzaFoyu = 3 }

public enum GorevDurumu { Atandi = 1, Tamamlandi = 2, Tamamlanmadi = 3 }

public enum BildirimDurumu { Yeni = 1, Incelendi = 2, DekanligaIletildi = 3, Kapatildi = 4 }

public enum IlisikDurumu { Inceleniyor = 1, IlisikKesildi = 2, DevamKarari = 3 }

/// <summary>Türkçe ekran etiketleri.</summary>
public static class Etiketler
{
    public static string Ad(this Rol r) => r switch
    {
        Rol.Dekanlik => "Dekanlık / Fakülte Sekreterliği",
        Rol.BolumBaskani => "Bölüm Başkanı",
        Rol.Danisman => "Danışman Öğretim Elemanı",
        Rol.Ogrenci => "Öğrenci",
        _ => r.ToString()
    };

    public static string Ad(this KatilimDurumu d) => d switch
    {
        KatilimDurumu.Aktif => "Aktif",
        KatilimDurumu.Pasif => "Pasif",
        KatilimDurumu.IlisikKesildi => "İlişiği Kesildi",
        KatilimDurumu.Tamamlandi => "Tamamlandı",
        _ => d.ToString()
    };

    public static string Ad(this PlanDurumu d) => d switch
    {
        PlanDurumu.Taslak => "Taslak",
        PlanDurumu.Gonderildi => "Onaya Gönderildi",
        PlanDurumu.Onaylandi => "Onaylandı",
        PlanDurumu.DuzeltmeIstendi => "Düzeltme İstendi",
        _ => d.ToString()
    };

    public static string Rozet(this PlanDurumu d) => d switch
    {
        PlanDurumu.Taslak => "secondary",
        PlanDurumu.Gonderildi => "info",
        PlanDurumu.Onaylandi => "success",
        PlanDurumu.DuzeltmeIstendi => "warning",
        _ => "secondary"
    };

    public static string Ad(this Dilim d) => d switch
    {
        Dilim.TamGun => "Tam gün",
        Dilim.Sabah => "Öğleden önce",
        Dilim.OgledenSonra => "Öğleden sonra",
        _ => d.ToString()
    };

    public static string Kisa(this Dilim d) => d switch
    {
        Dilim.TamGun => "Tam",
        Dilim.Sabah => "ÖÖ",
        Dilim.OgledenSonra => "ÖS",
        _ => d.ToString()
    };

    public static string Ad(this IzinTuru t) => t switch
    {
        IzinTuru.Mazeret => "Mazeret / Kişisel İzin",
        IzinTuru.SaglikRaporu => "Sağlık Raporu",
        IzinTuru.Idari => "İdari / Görevli İzin",
        IzinTuru.Diger => "Diğer",
        _ => t.ToString()
    };

    public static string Ad(this IzinDurumu d) => d switch
    {
        IzinDurumu.Bekliyor => "Bekliyor",
        IzinDurumu.Onaylandi => "Onaylandı",
        IzinDurumu.Reddedildi => "Reddedildi",
        IzinDurumu.IptalEdildi => "İptal Edildi",
        _ => d.ToString()
    };

    public static string Rozet(this IzinDurumu d) => d switch
    {
        IzinDurumu.Bekliyor => "warning",
        IzinDurumu.Onaylandi => "success",
        IzinDurumu.Reddedildi => "danger",
        _ => "secondary"
    };

    public static string Ad(this IzinHareketTuru t) => t switch
    {
        IzinHareketTuru.Kullanim => "Kullanım",
        IzinHareketTuru.Iade => "İade",
        IzinHareketTuru.KotaDegisikligi => "Kota Değişikliği",
        _ => t.ToString()
    };

    public static string Ad(this DevamDurumu d) => d switch
    {
        DevamDurumu.Geldi => "Geldi",
        DevamDurumu.Gelmedi => "Gelmedi",
        DevamDurumu.Izinli => "İzinli",
        _ => d.ToString()
    };

    public static string Ad(this DevamKaynagi k) => k switch
    {
        DevamKaynagi.Karekod => "Karekod",
        DevamKaynagi.Manuel => "Manuel (yetkili)",
        DevamKaynagi.ImzaFoyu => "İmza föyü",
        _ => k.ToString()
    };

    public static string Ad(this GorevDurumu d) => d switch
    {
        GorevDurumu.Atandi => "Devam Ediyor",
        GorevDurumu.Tamamlandi => "Tamamlandı",
        GorevDurumu.Tamamlanmadi => "Tamamlanmadı",
        _ => d.ToString()
    };

    public static string Rozet(this GorevDurumu d) => d switch
    {
        GorevDurumu.Atandi => "info",
        GorevDurumu.Tamamlandi => "success",
        GorevDurumu.Tamamlanmadi => "danger",
        _ => "secondary"
    };

    public static string Ad(this BildirimDurumu d) => d switch
    {
        BildirimDurumu.Yeni => "Yeni",
        BildirimDurumu.Incelendi => "İncelendi",
        BildirimDurumu.DekanligaIletildi => "Dekanlığa İletildi",
        BildirimDurumu.Kapatildi => "Kapatıldı",
        _ => d.ToString()
    };

    public static string Rozet(this BildirimDurumu d) => d switch
    {
        BildirimDurumu.Yeni => "danger",
        BildirimDurumu.Incelendi => "info",
        BildirimDurumu.DekanligaIletildi => "warning",
        _ => "secondary"
    };

    public static string Ad(this IlisikDurumu d) => d switch
    {
        IlisikDurumu.Inceleniyor => "İnceleniyor",
        IlisikDurumu.IlisikKesildi => "İlişik Kesildi",
        IlisikDurumu.DevamKarari => "Programa Devam Kararı",
        _ => d.ToString()
    };

    public static readonly string[] AyAdlari =
    {
        "", "Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran",
        "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık"
    };

    public static readonly string[] GunAdlari =
    {
        "Pazar", "Pazartesi", "Salı", "Çarşamba", "Perşembe", "Cuma", "Cumartesi"
    };

    public static string AyAd(int ay) => ay is >= 1 and <= 12 ? AyAdlari[ay] : ay.ToString();

    public static string GunAd(DateTime t) => GunAdlari[(int)t.DayOfWeek];

    /// <summary>1 = Pazartesi ... 7 = Pazar</summary>
    public static string HaftaGunuAd(int haftaGunu) => haftaGunu switch
    {
        1 => "Pazartesi", 2 => "Salı", 3 => "Çarşamba", 4 => "Perşembe", 5 => "Cuma",
        6 => "Cumartesi", 7 => "Pazar", _ => haftaGunu.ToString()
    };
}
