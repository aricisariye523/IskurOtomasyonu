using IskurOtomasyon.Data;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyon.Services;

/// <summary>Üst çubuktaki zil simgesinin okunmamış bildirim sayısı.</summary>
public class BildirimSayaciViewComponent : ViewComponent
{
    private readonly AppDbContext _db;
    public BildirimSayaciViewComponent(AppDbContext db) => _db = db;

    public async Task<IViewComponentResult> InvokeAsync()
    {
        int uid = UserClaimsPrincipal.KullaniciId();
        int n = uid == 0 ? 0 : await _db.Bildirimler.CountAsync(b => b.AliciId == uid && !b.Okundu);
        return new HtmlContentViewComponentResult(n > 0
            ? new HtmlString($"<span class=\"su-sayi\">{(n > 99 ? "99+" : n.ToString())}</span>")
            : HtmlString.Empty);
    }
}
