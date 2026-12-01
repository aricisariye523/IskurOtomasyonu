using System.Globalization;
using System.Security.Claims;
using System.Text;
using IskurOtomasyon.Models;

namespace IskurOtomasyon.Services;

/// <summary>Sunucu nerede çalışırsa çalışsın Türkiye saatini verir.</summary>
public static class Saat
{
    private static readonly TimeZoneInfo Bolge = BolgeBul();

    private static TimeZoneInfo BolgeBul()
    {
        foreach (var id in new[] { "Europe/Istanbul", "Turkey Standard Time" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); } catch { /* sonraki */ }
        }
        return TimeZoneInfo.CreateCustomTimeZone("TR", TimeSpan.FromHours(3), "Türkiye", "Türkiye");
    }

    public static DateTime Simdi => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Bolge);
    public static DateTime Bugun => Simdi.Date;

    /// <summary>Haftanın Pazartesi günü.</summary>
    public static DateTime HaftaBasi(DateTime t)
    {
        int fark = ((int)t.DayOfWeek + 6) % 7;
        return t.Date.AddDays(-fark);
    }

    /// <summary>1 = Pazartesi ... 7 = Pazar</summary>
    public static int HaftaGunu(DateTime t) => ((int)t.DayOfWeek + 6) % 7 + 1;

    public static bool HaftaSonu(DateTime t) => t.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
}

public static class Dogrulama
{
    /// <summary>T.C. kimlik numarası algoritma kontrolü.</summary>
    public static bool TcGecerliMi(string? tc)
    {
        if (string.IsNullOrWhiteSpace(tc) || tc.Length != 11 || !tc.All(char.IsDigit) || tc[0] == '0')
            return false;
        int[] d = tc.Select(c => c - '0').ToArray();
        int tek = d[0] + d[2] + d[4] + d[6] + d[8];
        int cift = d[1] + d[3] + d[5] + d[7];
        int h10 = ((tek * 7) - cift) % 10;
        if (h10 < 0) h10 += 10;
        if (h10 != d[9]) return false;
        int toplam = 0;
        for (int i = 0; i < 10; i++) toplam += d[i];
        return toplam % 10 == d[10];
    }

    public static string IbanTemizle(string? iban) =>
        new string((iban ?? "").Where(c => !char.IsWhiteSpace(c)).ToArray()).ToUpperInvariant();

    /// <summary>TR IBAN: 26 karakter ve MOD-97 kontrolü.</summary>
    public static bool IbanGecerliMi(string? iban)
    {
        var s = IbanTemizle(iban);
        if (s.Length != 26 || !s.StartsWith("TR") || !s.Skip(2).All(char.IsDigit)) return false;
        var yeniden = s.Substring(4) + s.Substring(0, 4);
        int kalan = 0;
        foreach (char c in yeniden)
        {
            string parca = char.IsLetter(c) ? (c - 'A' + 10).ToString(CultureInfo.InvariantCulture) : c.ToString();
            foreach (char p in parca) kalan = (kalan * 10 + (p - '0')) % 97;
        }
        return kalan == 1;
    }

    public static string IbanBicimle(string? iban)
    {
        var s = IbanTemizle(iban);
        var sb = new StringBuilder();
        for (int i = 0; i < s.Length; i++)
        {
            if (i > 0 && i % 4 == 0) sb.Append(' ');
            sb.Append(s[i]);
        }
        return sb.ToString();
    }

    public static string TelefonTemizle(string? tel) =>
        new string((tel ?? "").Where(char.IsDigit).ToArray());
}

/// <summary>Hassas verilerin yetkisiz ekranlarda maskelenmesi.</summary>
public static class Maske
{
    public static string Tc(string? tc) =>
        string.IsNullOrEmpty(tc) ? "—" : (tc.Length <= 2 ? "**" : new string('*', tc.Length - 2) + tc[^2..]);

    public static string Iban(string? iban)
    {
        var s = Dogrulama.IbanTemizle(iban);
        if (s.Length < 8) return string.IsNullOrEmpty(s) ? "—" : "****";
        return s[..4] + " **** **** **** **** " + s[^4..];
    }

    public static string Telefon(string? tel)
    {
        if (string.IsNullOrEmpty(tel)) return "—";
        return tel.Length <= 4 ? "****" : new string('*', tel.Length - 4) + tel[^4..];
    }
}

public static class KullaniciUzantilari
{
    public static int KullaniciId(this ClaimsPrincipal u) =>
        int.TryParse(u.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    public static Rol? Rolu(this ClaimsPrincipal u) =>
        Enum.TryParse<Rol>(u.FindFirstValue(ClaimTypes.Role), out var r) ? r : null;

    public static int? BolumId(this ClaimsPrincipal u) =>
        int.TryParse(u.FindFirstValue("BolumId"), out var id) ? id : null;

    public static string AdSoyad(this ClaimsPrincipal u) => u.FindFirstValue(ClaimTypes.Name) ?? "";
}

public static class Bicim
{
    private static readonly CultureInfo Tr = new("tr-TR");

    public static string Tarih(DateTime? t) => t.HasValue ? t.Value.ToString("dd.MM.yyyy", Tr) : "—";
    public static string TarihSaat(DateTime? t) => t.HasValue ? t.Value.ToString("dd.MM.yyyy HH:mm", Tr) : "—";
    public static string Gun(decimal g) => g % 1 == 0 ? g.ToString("0", Tr) : g.ToString("0.0", Tr);
    public static string SaatMetni(int dakika) => (dakika / 60m).ToString(dakika % 60 == 0 ? "0" : "0.0", Tr);
    public static string AyYil(int yil, int ay) => $"{Etiketler.AyAd(ay)} {yil}";
}
