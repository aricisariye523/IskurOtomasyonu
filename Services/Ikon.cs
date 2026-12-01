using Microsoft.AspNetCore.Html;

namespace IskurOtomasyon.Services;

/// <summary>Sayfaya gömülü SVG ikon setinden ikon çizer (internet bağlantısı gerektirmez).</summary>
public static class Ikon
{
    public static IHtmlContent Ciz(string ad, string? sinif = null) =>
        new HtmlString($"<svg class=\"ik {sinif}\" aria-hidden=\"true\" focusable=\"false\"><use href=\"#ik-{ad}\"></use></svg>");
}
