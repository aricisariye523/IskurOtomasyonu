using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace IskurOtomasyon.Services;

/// <summary>Ekranda gösterilen ve dışa aktarılan her rapor bu ortak tabloya dönüştürülür.</summary>
public class RaporTablosu
{
    public string Baslik { get; set; } = "";
    public string? AltBaslik { get; set; }
    public List<string> Sutunlar { get; set; } = new();
    public HashSet<int> SayisalSutunlar { get; set; } = new();
    public List<List<string>> Satirlar { get; set; } = new();
    /// <summary>Satır vurgusu: "", "uyari", "tehlike", "basari"</summary>
    public List<string> SatirSiniflari { get; set; } = new();
    /// <summary>İsteğe bağlı: satır → öğrenci detay bağlantısı için katılım kimliği</summary>
    public List<int?> SatirKatilimlari { get; set; } = new();
    public List<string> Dipnotlar { get; set; } = new();

    public void SatirEkle(List<string> hucreler, string sinif = "", int? katilimId = null)
    {
        Satirlar.Add(hucreler);
        SatirSiniflari.Add(sinif);
        SatirKatilimlari.Add(katilimId);
    }
}

public static class DisaAktarim
{
    private static readonly CultureInfo Tr = new("tr-TR");

    /// <summary>Excel'in Türkçe karakterleri doğru açması için UTF-8 BOM ve ; ayırıcı kullanılır.</summary>
    public static byte[] Csv(RaporTablosu t)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(";", t.Sutunlar.Select(CsvHucre)));
        foreach (var s in t.Satirlar) sb.AppendLine(string.Join(";", s.Select(CsvHucre)));
        var veri = Encoding.UTF8.GetBytes(sb.ToString());
        return Encoding.UTF8.GetPreamble().Concat(veri).ToArray();
    }

    private static string CsvHucre(string? h)
    {
        h ??= "";
        // Formül enjeksiyonuna karşı (=, +, -, @ ile başlayan metinler)
        if (h.Length > 0 && "=+-@".Contains(h[0]) && !decimal.TryParse(h, NumberStyles.Number, Tr, out _)) h = "'" + h;
        bool tirnak = h.Contains(';') || h.Contains('"') || h.Contains('\n') || h.Contains('\r');
        h = h.Replace("\"", "\"\"");
        return tirnak ? $"\"{h}\"" : h;
    }

    /// <summary>Harici kütüphane gerektirmeyen, Office Open XML biçiminde .xlsx üretir.</summary>
    public static byte[] Xlsx(RaporTablosu t)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            Yaz(zip, "[Content_Types].xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
                "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
                "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>" +
                "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>" +
                "</Types>");
            Yaz(zip, "_rels/.rels",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>" +
                "</Relationships>");
            Yaz(zip, "xl/workbook.xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">" +
                "<sheets><sheet name=\"Rapor\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
            Yaz(zip, "xl/_rels/workbook.xml.rels",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>" +
                "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>" +
                "</Relationships>");
            Yaz(zip, "xl/styles.xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
                "<fonts count=\"3\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font>" +
                "<font><b/><sz val=\"11\"/><color rgb=\"FFFFFFFF\"/><name val=\"Calibri\"/></font>" +
                "<font><b/><sz val=\"13\"/><color rgb=\"FF1C458B\"/><name val=\"Calibri\"/></font></fonts>" +
                "<fills count=\"3\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill>" +
                "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FF1C458B\"/><bgColor indexed=\"64\"/></patternFill></fill></fills>" +
                "<borders count=\"2\"><border><left/><right/><top/><bottom/><diagonal/></border>" +
                "<border><left style=\"thin\"><color rgb=\"FFD0D7E5\"/></left><right style=\"thin\"><color rgb=\"FFD0D7E5\"/></right>" +
                "<top style=\"thin\"><color rgb=\"FFD0D7E5\"/></top><bottom style=\"thin\"><color rgb=\"FFD0D7E5\"/></bottom><diagonal/></border></borders>" +
                "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
                "<cellXfs count=\"5\">" +
                "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
                "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\"/>" +
                "<xf numFmtId=\"49\" fontId=\"0\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyNumberFormat=\"1\" applyBorder=\"1\"/>" +
                "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyBorder=\"1\"/>" +
                "<xf numFmtId=\"0\" fontId=\"2\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/>" +
                "</cellXfs><cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles></styleSheet>");

            var sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
            sb.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");
            if (t.Sutunlar.Count > 0) sb.Append("<cols>");
            for (int c = 0; c < t.Sutunlar.Count; c++)
            {
                int uzun = t.Sutunlar[c].Length;
                foreach (var s in t.Satirlar) if (c < s.Count && s[c] != null) uzun = Math.Max(uzun, s[c].Length);
                double gen = Math.Min(Math.Max(uzun + 2, 6), 50);
                sb.Append($"<col min=\"{c + 1}\" max=\"{c + 1}\" width=\"{gen.ToString(CultureInfo.InvariantCulture)}\" customWidth=\"1\"/>");
            }
            if (t.Sutunlar.Count > 0) sb.Append("</cols>");
            sb.Append("<sheetData>");

            int satir = 1;
            sb.Append($"<row r=\"{satir}\">");
            sb.Append(MetinHucre(0, satir, t.Baslik + (string.IsNullOrEmpty(t.AltBaslik) ? "" : " — " + t.AltBaslik), 4));
            sb.Append("</row>");
            satir += 2;

            sb.Append($"<row r=\"{satir}\">");
            for (int c = 0; c < t.Sutunlar.Count; c++) sb.Append(MetinHucre(c, satir, t.Sutunlar[c], 1));
            sb.Append("</row>");

            foreach (var s in t.Satirlar)
            {
                satir++;
                sb.Append($"<row r=\"{satir}\">");
                for (int c = 0; c < s.Count; c++)
                {
                    var deger = s[c] ?? "";
                    if (t.SayisalSutunlar.Contains(c) && decimal.TryParse(deger, NumberStyles.Number, Tr, out var sayi))
                        sb.Append($"<c r=\"{Ref(c, satir)}\" s=\"3\"><v>{sayi.ToString(CultureInfo.InvariantCulture)}</v></c>");
                    else
                        sb.Append(MetinHucre(c, satir, deger, 2));
                }
                sb.Append("</row>");
            }
            foreach (var d in t.Dipnotlar)
            {
                satir += 1;
                sb.Append($"<row r=\"{satir}\">{MetinHucre(0, satir, d, 0)}</row>");
            }
            sb.Append("</sheetData></worksheet>");
            Yaz(zip, "xl/worksheets/sheet1.xml", sb.ToString());
        }
        return ms.ToArray();
    }

    private static string MetinHucre(int c, int r, string deger, int stil) =>
        $"<c r=\"{Ref(c, r)}\" t=\"inlineStr\" s=\"{stil}\"><is><t xml:space=\"preserve\">{SecurityElement.Escape(Temizle(deger))}</t></is></c>";

    /// <summary>XML 1.0'da geçersiz kontrol karakterlerini çıkarır.</summary>
    private static string Temizle(string s) =>
        new string(s.Where(ch => ch == '\t' || ch == '\n' || ch == '\r' || ch >= 0x20).ToArray());

    private static string Ref(int c, int r)
    {
        string harf = "";
        int n = c + 1;
        while (n > 0)
        {
            int m = (n - 1) % 26;
            harf = (char)('A' + m) + harf;
            n = (n - 1) / 26;
        }
        return harf + r.ToString(CultureInfo.InvariantCulture);
    }

    private static void Yaz(ZipArchive zip, string ad, string icerik)
    {
        var e = zip.CreateEntry(ad, CompressionLevel.Optimal);
        using var s = new StreamWriter(e.Open(), new UTF8Encoding(false));
        s.Write(icerik);
    }
}
