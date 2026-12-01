using System.Security.Claims;
using IskurOtomasyon.Data;
using IskurOtomasyon.Models;
using IskurOtomasyon.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyon.Controllers;

public class HesapController : TemelController
{
    private readonly AppDbContext _db;
    private readonly DenetimServisi _denetim;
    private readonly PasswordHasher<Kullanici> _hasher = new();

    private const int AzamiHataliGiris = 5;
    private static readonly TimeSpan KilitSuresi = TimeSpan.FromMinutes(15);

    public HesapController(AppDbContext db, DenetimServisi denetim)
    {
        _db = db;
        _denetim = denetim;
    }

    [AllowAnonymous, HttpGet]
    public IActionResult Giris(string? returnUrl)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Panel");
        return View(new GirisModel { DonusAdresi = returnUrl });
    }

    [AllowAnonymous, HttpPost, EnableRateLimiting("giris")]
    public async Task<IActionResult> Giris(GirisModel m)
    {
        if (!ModelState.IsValid) return View(m);
        var kAdi = m.KullaniciAdi.Trim();
        var k = await _db.Kullanicilar.FirstOrDefaultAsync(x => x.KullaniciAdi == kAdi);
        var simdi = Saat.Simdi;

        if (k != null && k.KilitBitis.HasValue && k.KilitBitis > simdi)
        {
            ModelState.AddModelError("", $"Çok sayıda hatalı deneme nedeniyle hesap {Math.Ceiling((k.KilitBitis.Value - simdi).TotalMinutes)} dakika kilitli.");
            return View(m);
        }

        var dogru = k != null && _hasher.VerifyHashedPassword(k, k.SifreHash, m.Sifre) != PasswordVerificationResult.Failed;
        if (!dogru)
        {
            if (k != null)
            {
                k.HataliGirisSayisi++;
                if (k.HataliGirisSayisi >= AzamiHataliGiris)
                {
                    k.KilitBitis = simdi.Add(KilitSuresi);
                    k.HataliGirisSayisi = 0;
                }
                await _db.SaveChangesAsync();
            }
            await _denetim.YazAsync("GirisBasarisiz", "Kullanici", k?.Id, $"Kullanıcı adı: {kAdi}");
            ModelState.AddModelError("", "Kullanıcı adı veya şifre hatalı.");
            return View(m);
        }

        if (!k!.Aktif)
        {
            ModelState.AddModelError("", "Hesabınız pasif durumdadır. Fakülte Sekreterliği ile iletişime geçin.");
            return View(m);
        }

        k.HataliGirisSayisi = 0;
        k.KilitBitis = null;
        k.SonGiris = simdi;
        await _db.SaveChangesAsync();
        await OturumAcAsync(k);
        await _denetim.YazAsync("GirisBasarili", "Kullanici", k.Id);

        if (k.SifreDegistirmeli) return RedirectToAction(nameof(SifreDegistir));
        if (!string.IsNullOrEmpty(m.DonusAdresi) && Url.IsLocalUrl(m.DonusAdresi)) return LocalRedirect(m.DonusAdresi);
        return RedirectToAction("Index", "Panel");
    }

    private async Task OturumAcAsync(Kullanici k)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, k.Id.ToString()),
            new(ClaimTypes.Name, k.GorunenAd),
            new(ClaimTypes.Role, k.Rol.ToString()),
            new("KullaniciAdi", k.KullaniciAdi)
        };
        if (k.BolumId.HasValue) claims.Add(new Claim("BolumId", k.BolumId.Value.ToString()));
        var kimlik = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(kimlik));
    }

    [HttpPost]
    public async Task<IActionResult> Cikis()
    {
        await _denetim.YazAsync("Cikis", "Kullanici", KullaniciId);
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Giris));
    }

    [AllowAnonymous, HttpGet]
    public IActionResult IlkKayit() => View(new IlkKayitModel());

    /// <summary>Programa kabul edilen (ön kaydı yapılmış) öğrencinin ilk girişte hesap oluşturması.</summary>
    [AllowAnonymous, HttpPost, EnableRateLimiting("giris")]
    public async Task<IActionResult> IlkKayit(IlkKayitModel m)
    {
        if (!ModelState.IsValid) return View(m);
        if (!SifreGucluMu(m.Sifre))
        {
            ModelState.AddModelError(nameof(m.Sifre), "Şifre en az bir harf ve bir rakam içermelidir.");
            return View(m);
        }
        var no = m.OgrenciNo.Trim();
        var soyad = m.Soyad.Trim();
        var ogr = await _db.Ogrenciler.FirstOrDefaultAsync(o => o.OgrenciNo == no && o.Soyad == soyad);
        if (ogr == null)
        {
            await _denetim.YazAsync("IlkKayitBasarisiz", "Ogrenci", null, $"No: {no}");
            ModelState.AddModelError("", "Bu bilgilerle programa kabul edilmiş öğrenci kaydı bulunamadı. Fakülte Sekreterliği ile iletişime geçin.");
            return View(m);
        }
        if (ogr.KullaniciId.HasValue || await _db.Kullanicilar.AnyAsync(x => x.KullaniciAdi == no))
        {
            ModelState.AddModelError("", "Bu öğrenci numarası için hesap zaten oluşturulmuş. Giriş ekranını kullanın.");
            return View(m);
        }
        bool aktifKatilim = await _db.Katilimlar.AnyAsync(k => k.OgrenciId == ogr.Id && k.Durum == KatilimDurumu.Aktif);
        if (!aktifKatilim)
        {
            ModelState.AddModelError("", "Aktif İŞKUR program katılımınız bulunmuyor.");
            return View(m);
        }

        var kul = new Kullanici { KullaniciAdi = no, AdSoyad = ogr.AdSoyad, Rol = Rol.Ogrenci, Aktif = true, SonGiris = Saat.Simdi };
        kul.SifreHash = _hasher.HashPassword(kul, m.Sifre);
        _db.Kullanicilar.Add(kul);
        await _db.SaveChangesAsync();
        ogr.KullaniciId = kul.Id;
        await _db.SaveChangesAsync();
        await OturumAcAsync(kul);
        await _denetim.YazAsync("IlkKayit", "Ogrenci", ogr.Id);
        Basari("Hesabınız oluşturuldu. Ana paneldeki adımları izleyerek profilinizi tamamlayın.");
        return RedirectToAction("Index", "Ogrenci");
    }

    [HttpGet]
    public IActionResult SifreDegistir() => View(new SifreDegistirModel());

    [HttpPost]
    public async Task<IActionResult> SifreDegistir(SifreDegistirModel m)
    {
        if (!ModelState.IsValid) return View(m);
        var k = await _db.Kullanicilar.FindAsync(KullaniciId);
        if (k == null) return RedirectToAction(nameof(Giris));
        if (_hasher.VerifyHashedPassword(k, k.SifreHash, m.MevcutSifre) == PasswordVerificationResult.Failed)
        {
            ModelState.AddModelError(nameof(m.MevcutSifre), "Mevcut şifre hatalı.");
            return View(m);
        }
        if (!SifreGucluMu(m.YeniSifre))
        {
            ModelState.AddModelError(nameof(m.YeniSifre), "Şifre en az bir harf ve bir rakam içermelidir.");
            return View(m);
        }
        k.SifreHash = _hasher.HashPassword(k, m.YeniSifre);
        k.SifreDegistirmeli = false;
        await _db.SaveChangesAsync();
        await _denetim.YazAsync("SifreDegistirildi", "Kullanici", k.Id);
        Basari("Şifreniz değiştirildi.");
        return RedirectToAction("Index", "Panel");
    }

    [AllowAnonymous]
    public IActionResult YetkisizErisim() => View();

    public static bool SifreGucluMu(string s) => s.Length >= 8 && s.Any(char.IsLetter) && s.Any(char.IsDigit);
}
