using System.Security.Claims;
using IskurOtomasyon.Data;
using IskurOtomasyon.Models;
using Microsoft.EntityFrameworkCore;

namespace IskurOtomasyon.Services;

/// <summary>
/// Rol bazlı veri kapsamı. Her sorgu buradan geçer:
/// Dekanlık → fakülte geneli, Bölüm Başkanı → kendi bölümü,
/// Danışman → kendisine atanmış öğrenciler, Öğrenci → yalnızca kendisi.
/// </summary>
public class ErisimServisi
{
    private readonly AppDbContext _db;
    public ErisimServisi(AppDbContext db) => _db = db;

    public IQueryable<Katilim> KapsamliKatilimlar(ClaimsPrincipal u)
    {
        var q = _db.Katilimlar.AsQueryable();
        int uid = u.KullaniciId();
        switch (u.Rolu())
        {
            case Rol.Dekanlik:
                return q;
            case Rol.BolumBaskani:
                int bolumId = u.BolumId() ?? -1;
                return q.Where(k => k.Ogrenci.BolumId == bolumId);
            case Rol.Danisman:
                return q.Where(k => k.DanismanAtamalari.Any(a => a.DanismanId == uid && a.BitisTarihi == null));
            case Rol.Ogrenci:
                return q.Where(k => k.Ogrenci.KullaniciId == uid);
            default:
                return q.Where(k => false);
        }
    }

    public Task<bool> ErisebilirMiAsync(ClaimsPrincipal u, int katilimId) =>
        KapsamliKatilimlar(u).AnyAsync(k => k.Id == katilimId);

    /// <summary>T.C. kimlik no ve IBAN'ın açık hâlini yalnızca Dekanlık görür.</summary>
    public static bool HassasVeriGorebilir(ClaimsPrincipal u) => u.Rolu() == Rol.Dekanlik;

    /// <summary>Öğrencinin güncel katılımı: önce aktif olan, yoksa en yenisi.</summary>
    public Task<Katilim?> OgrenciKatilimiAsync(int kullaniciId) =>
        _db.Katilimlar
            .Include(k => k.Ogrenci).ThenInclude(o => o.Bolum)
            .Include(k => k.Donem)
            .Where(k => k.Ogrenci.KullaniciId == kullaniciId)
            .OrderBy(k => k.Durum == KatilimDurumu.Aktif ? 0 : 1)
            .ThenByDescending(k => k.BaslangicTarihi)
            .FirstOrDefaultAsync();

    public Task<BirimAtama?> AktifBirimAsync(int katilimId) =>
        _db.BirimAtamalari.Include(b => b.Birim)
            .Where(b => b.KatilimId == katilimId && b.BitisTarihi == null)
            .OrderByDescending(b => b.BaslangicTarihi)
            .FirstOrDefaultAsync();

    public Task<DanismanAtama?> AktifDanismanAsync(int katilimId) =>
        _db.DanismanAtamalari.Include(b => b.Danisman)
            .Where(b => b.KatilimId == katilimId && b.BitisTarihi == null)
            .OrderByDescending(b => b.BaslangicTarihi)
            .FirstOrDefaultAsync();
}
