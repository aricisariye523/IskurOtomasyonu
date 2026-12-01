using IskurOtomasyon.Services;
using Microsoft.AspNetCore.Mvc;

namespace IskurOtomasyon.Controllers;

public abstract class TemelController : Controller
{
    protected int KullaniciId => User.KullaniciId();

    protected void Basari(string mesaj) => TempData["Basari"] = mesaj;
    protected void Hata(string mesaj) => TempData["Hata"] = mesaj;
    protected void Uyari(string mesaj) => TempData["Uyari"] = mesaj;

    protected void Sonuc(IslemSonucu s)
    {
        if (s.Basarili) Basari(s.Mesaj); else Hata(s.Mesaj);
    }

    protected IActionResult GeriDon(string? varsayilan = null)
    {
        var referer = Request.Headers.Referer.ToString();
        if (!string.IsNullOrEmpty(referer) && Uri.TryCreate(referer, UriKind.Absolute, out var u)
            && string.Equals(u.Host, Request.Host.Host, StringComparison.OrdinalIgnoreCase))
            return Redirect(u.PathAndQuery);
        return Redirect(varsayilan ?? "/");
    }

    protected static (int Yil, int Ay) AyDuzelt(int? yil, int? ay)
    {
        var b = Saat.Bugun;
        int y = yil is >= 2020 and <= 2100 ? yil.Value : b.Year;
        int a = ay is >= 1 and <= 12 ? ay.Value : b.Month;
        return (y, a);
    }
}
