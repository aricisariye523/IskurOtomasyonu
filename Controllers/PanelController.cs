using IskurOtomasyon.Models;
using IskurOtomasyon.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IskurOtomasyon.Controllers;

public class PanelController : TemelController
{
    public IActionResult Index() => User.Rolu() switch
    {
        Rol.Dekanlik => RedirectToAction("Index", "Dekanlik"),
        Rol.BolumBaskani => RedirectToAction("Index", "Bolum"),
        Rol.Danisman => RedirectToAction("Index", "Danisman"),
        Rol.Ogrenci => RedirectToAction("Index", "Ogrenci"),
        _ => RedirectToAction("Giris", "Hesap")
    };

    [AllowAnonymous, IgnoreAntiforgeryToken]
    public IActionResult Hata() => View("Durum", 500);

    [AllowAnonymous, IgnoreAntiforgeryToken]
    public IActionResult Durum(int id) => View(id);
}
