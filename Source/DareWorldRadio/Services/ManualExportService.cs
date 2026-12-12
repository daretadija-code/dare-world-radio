// Dare World Radio — Original software by Darko Tadić – Dare
// Copyright (C) 2026 Darko Tadić – Dare
// SPDX-License-Identifier: GPL-3.0-only
// Do not remove this copyright notice. See LICENSE, COPYRIGHT, and NOTICE.

using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Windows.Media;

namespace DareWorldRadio.Services;

public enum ManualExportFormat
{
    Pdf,
    Txt
}

/// <summary>
/// Exports the complete Dare World Radio user manual in accessible UTF-8 TXT and
/// fully searchable, screen-reader-accessible Unicode PDF (Type0/CIDFontType2 TrueType embedding
/// with ToUnicode CMap, PDF /Lang metadata, document outline/bookmarks, CJK and Arabic RTL shaping).
/// </summary>
public static class ManualExportService
{
    public static string BuildSuggestedFileName(string? languageCode, ManualExportFormat format)
    {
        var normalized = LocalizationService.NormalizeLanguageCode(languageCode);
        var ext = format == ManualExportFormat.Pdf ? "pdf" : "txt";
        return $"Dare_World_Radio_{LicenseContentProvider.AppVersion}_Manual_{normalized}.{ext}";
    }

    public static string BuildCompletePlainText(
        LocalizationService loc,
        IReadOnlyDictionary<string, string>? activeShortcuts = null)
    {
        var topics = HelpContentProvider.GetTopics(loc, activeShortcuts);
        var complete = topics.FirstOrDefault(t => t.Id == "complete");
        if (complete is not null && !string.IsNullOrWhiteSpace(complete.Content))
        {
            return complete.Content;
        }

        var sb = new StringBuilder();
        foreach (var t in topics)
        {
            sb.AppendLine(t.Title);
            sb.AppendLine(new string('=', Math.Min(60, Math.Max(12, t.Title.Length))));
            sb.AppendLine(t.Content);
            sb.AppendLine();
        }
        return sb.ToString().TrimEnd();
    }

    public static void ExportTxt(
        string outputPath,
        LocalizationService loc,
        IReadOnlyDictionary<string, string>? activeShortcuts = null)
    {
        var dir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrWhiteSpace(dir))
            Directory.CreateDirectory(dir);

        var text = BuildCompletePlainText(loc, activeShortcuts);
        // UTF-8 with BOM ensures Windows Notepad and screen readers detect Cyrillic/CJK/Arabic instantly
        File.WriteAllText(outputPath, text + Environment.NewLine, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    public static void ExportPdf(
        string outputPath,
        LocalizationService loc,
        IReadOnlyDictionary<string, string>? activeShortcuts = null)
    {
        var dir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrWhiteSpace(dir))
            Directory.CreateDirectory(dir);

        var topics = HelpContentProvider.GetTopics(loc, activeShortcuts)
            .Where(t => t.Id != "complete")
            .ToList();
        var docTitle = $"Dare World Radio {LicenseContentProvider.AppVersion} — {loc["Help_Topic_Complete"]}";
        var langCode = loc.CurrentLanguageCode;
        var isRtl = LocalizationService.IsRightToLeftLanguage(langCode);

        var pdfBytes = BuildAccessibleUnicodePdf(docTitle, langCode, isRtl, topics);
        File.WriteAllBytes(outputPath, pdfBytes);
    }

    private static byte[] BuildAccessibleUnicodePdf(
        string docTitle,
        string langCode,
        bool isRtl,
        IReadOnlyList<HelpTopicItem> sections)
    {
        var fontData = ResolveEmbeddedTrueTypeFont(langCode);
        if (fontData is null)
        {
            // Ultra-safe fallback to ASCII/WinAnsi Helvetica if no system TTF font could be opened
            return BuildFallbackWinAnsiPdf(docTitle, langCode, sections);
        }

        const double pageWidth = 595.28;   // A4 portrait points
        const double pageHeight = 841.89;
        const double marginLeft = 48;
        const double marginRight = 48;
        const double marginTop = 52;
        const double marginBottom = 52;
        const double usableWidth = pageWidth - marginLeft - marginRight;

        // Track every glyph used -> original Unicode char for /ToUnicode CMap & /W widths array
        var usedGlyphs = new SortedDictionary<ushort, (int Width1000, char OriginalChar)>();

        List<ushort> EncodeTextToGlyphs(string text, out double totalWidthAtSize1)
        {
            var processed = isRtl ? ShapeArabicForVisualPdf(text) : text;
            var glyphs = new List<ushort>(processed.Length);
            double w = 0;

            foreach (var ch in processed)
            {
                if (ch is '\r' or '\n') continue;
                ushort gid = 0;
                if (fontData.GlyphTypeface.CharacterToGlyphMap.TryGetValue(ch, out var mapped))
                {
                    gid = mapped;
                }
                else if (fontData.GlyphTypeface.CharacterToGlyphMap.TryGetValue(' ', out var spaceGid))
                {
                    gid = spaceGid;
                }

                var adv = fontData.GlyphTypeface.AdvanceWidths.TryGetValue(gid, out var a) ? a : 0.5;
                var w1000 = (int)Math.Round(adv * 1000.0);
                if (!usedGlyphs.ContainsKey(gid))
                {
                    usedGlyphs[gid] = (w1000, UnshapeArabicCharForToUnicode(ch));
                }
                glyphs.Add(gid);
                w += adv;
            }

            totalWidthAtSize1 = w;
            return glyphs;
        }

        List<string> WrapParagraph(string paragraph, double fontSize)
        {
            if (string.IsNullOrEmpty(paragraph))
                return [string.Empty];

            var lines = new List<string>();
            var current = new StringBuilder();
            double currentWidth = 0;

            // Support both space-delimited scripts and CJK character wrapping
            var tokens = TokenizeForWrapping(paragraph);
            foreach (var token in tokens)
            {
                EncodeTextToGlyphs(token, out var tokenW1);
                var tokenWidth = tokenW1 * fontSize;

                if (current.Length > 0 && currentWidth + tokenWidth > usableWidth)
                {
                    lines.Add(current.ToString().TrimEnd());
                    current.Clear();
                    currentWidth = 0;
                    var trimmed = token.TrimStart();
                    if (trimmed.Length == 0) continue;
                    EncodeTextToGlyphs(trimmed, out var trimmedW1);
                    current.Append(trimmed);
                    currentWidth = trimmedW1 * fontSize;
                }
                else
                {
                    current.Append(token);
                    currentWidth += tokenWidth;
                }
            }

            if (current.Length > 0)
                lines.Add(current.ToString().TrimEnd());

            return lines;
        }

        // Lay out all lines across A4 pages
        var pages = new List<StringBuilder>();
        var bookmarks = new List<(string Title, int PageIndex, double Y)>();

        StringBuilder StartNewPage()
        {
            var sb = new StringBuilder();
            pages.Add(sb);
            return sb;
        }

        var currentPage = StartNewPage();
        double cursorY = pageHeight - marginTop;

        void EmitLine(string text, double fontSize, double lineLeading, bool isHeading = false)
        {
            if (cursorY - lineLeading < marginBottom)
            {
                currentPage = StartNewPage();
                cursorY = pageHeight - marginTop;
            }

            if (!string.IsNullOrEmpty(text))
            {
                var glyphs = EncodeTextToGlyphs(text, out var widthAt1);
                var textWidth = widthAt1 * fontSize;
                var x = isRtl ? Math.Max(marginLeft, pageWidth - marginRight - textWidth) : marginLeft;
                var y = cursorY - fontSize;

                var hex = new StringBuilder(glyphs.Count * 4);
                foreach (var gid in glyphs)
                    hex.Append(gid.ToString("X4", CultureInfo.InvariantCulture));

                currentPage.Append("BT ");
                if (isHeading)
                    currentPage.Append("0.08 0.28 0.55 rg ");
                else
                    currentPage.Append("0.10 0.10 0.12 rg ");
                currentPage.Append(FormattableString.Invariant($"/F1 {fontSize:0.##} Tf 1 0 0 1 {x:0.##} {y:0.##} Tm <{hex}> Tj ET\n"));
            }

            cursorY -= lineLeading;
        }

        // Document title header
        foreach (var line in WrapParagraph(docTitle, 16))
            EmitLine(line, 16, 22, isHeading: true);

        EmitLine($"Author: Darko Tadić  |  {LicenseContentProvider.AuthorEmail}  |  {UpdateService.OfficialRepoUrl}", 9.5, 16, isHeading: false);
        cursorY -= 8;

        // Horizontal divider rule
        currentPage.Append(FormattableString.Invariant($"0.75 0.78 0.82 RG 0.8 w {marginLeft:0.##} {cursorY:0.##} m {pageWidth - marginRight:0.##} {cursorY:0.##} l S\n"));
        cursorY -= 14;

        // Sections
        foreach (var sec in sections)
        {
            if (cursorY < marginBottom + 60)
            {
                currentPage = StartNewPage();
                cursorY = pageHeight - marginTop;
            }

            bookmarks.Add((sec.Title, pages.Count - 1, cursorY));

            foreach (var hLine in WrapParagraph(sec.Title, 13))
                EmitLine(hLine, 13, 18.5, isHeading: true);
            cursorY -= 3;

            var paragraphs = sec.Content.Replace("\r\n", "\n").Split('\n');
            foreach (var rawPara in paragraphs)
            {
                if (string.IsNullOrWhiteSpace(rawPara))
                {
                    cursorY -= 6;
                    if (cursorY < marginBottom)
                    {
                        currentPage = StartNewPage();
                        cursorY = pageHeight - marginTop;
                    }
                    continue;
                }

                foreach (var bodyLine in WrapParagraph(rawPara, 10.5))
                    EmitLine(bodyLine, 10.5, 15.2, isHeading: false);
            }
            cursorY -= 10;
        }

        // Page footers ("1 / N")
        for (var i = 0; i < pages.Count; i++)
        {
            var footerText = $"Dare World Radio {LicenseContentProvider.AppVersion}  —  {i + 1} / {pages.Count}";
            var glyphs = EncodeTextToGlyphs(footerText, out var w1);
            var x = (pageWidth - w1 * 9.0) / 2.0;
            var hex = new StringBuilder(glyphs.Count * 4);
            foreach (var gid in glyphs)
                hex.Append(gid.ToString("X4", CultureInfo.InvariantCulture));
            pages[i].Append(FormattableString.Invariant($"BT 0.45 0.47 0.50 rg /F1 9 Tf 1 0 0 1 {x:0.##} 26 Tm <{hex}> Tj ET\n"));
        }

        // Assemble PDF objects
        // Object layout:
        // 1: Catalog
        // 2: Pages
        // 3: Type0 Font
        // 4: CIDFontType2
        // 5: FontDescriptor
        // 6: FontFile2 (FlateCompressed TTF)
        // 7: ToUnicode CMap
        // 8: Info dictionary
        // 9: Outlines root
        // 10 .. 10+pages.Count-1: Page objects
        // 10+pages.Count .. 10+2*pages.Count-1: Page Content streams
        // Remaining: Outline bookmark items
        var objects = new Dictionary<int, byte[]>();

        var firstPageObj = 10;
        var firstContentObj = firstPageObj + pages.Count;
        var firstBookmarkObj = firstContentObj + pages.Count;

        // 6: Embedded TTF stream
        var compressedFont = FlateCompress(fontData.TtfBytes);
        objects[6] = BuildStreamObject(
            $"<< /Length {compressedFont.Length} /Length1 {fontData.TtfBytes.Length} /Filter /FlateDecode >>",
            compressedFont);

        // 7: ToUnicode CMap stream
        var toUnicodeBytes = FlateCompress(Encoding.ASCII.GetBytes(BuildToUnicodeCMap(usedGlyphs)));
        objects[7] = BuildStreamObject(
            $"<< /Length {toUnicodeBytes.Length} /Filter /FlateDecode >>",
            toUnicodeBytes);

        // 5: FontDescriptor
        var ascent = (int)Math.Round(fontData.GlyphTypeface.Baseline * 1000.0);
        var descent = -(int)Math.Round(Math.Max(0.15, fontData.GlyphTypeface.Height - fontData.GlyphTypeface.Baseline) * 1000.0);
        var capHeight = (int)Math.Round(fontData.GlyphTypeface.CapsHeight * 1000.0);
        var postScriptName = SanitizePdfName(fontData.PostScriptName);
        objects[5] = Encoding.ASCII.GetBytes(
            $"<< /Type /FontDescriptor /FontName /{postScriptName} /Flags 32 /FontBBox [-500 {descent} 1500 {ascent}] /ItalicAngle 0 /Ascent {ascent} /Descent {descent} /CapHeight {capHeight} /StemV 80 /FontFile2 6 0 R >>");

        // 4: CIDFontType2 with /W widths
        var wBuilder = new StringBuilder("[");
        foreach (var kv in usedGlyphs)
        {
            wBuilder.Append(kv.Key.ToString(CultureInfo.InvariantCulture));
            wBuilder.Append(" [");
            wBuilder.Append(kv.Value.Width1000.ToString(CultureInfo.InvariantCulture));
            wBuilder.Append("] ");
        }
        wBuilder.Append(']');
        objects[4] = Encoding.ASCII.GetBytes(
            $"<< /Type /Font /Subtype /CIDFontType2 /BaseFont /{postScriptName} /CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >> /FontDescriptor 5 0 R /DW 600 /CIDToGIDMap /Identity /W {wBuilder} >>");

        // 3: Type0 composite font
        objects[3] = Encoding.ASCII.GetBytes(
            $"<< /Type /Font /Subtype /Type0 /BaseFont /{postScriptName} /Encoding /Identity-H /DescendantFonts [4 0 R] /ToUnicode 7 0 R >>");

        // 8: Info dictionary (UTF-16BE BOM strings for full Unicode metadata)
        objects[8] = Encoding.ASCII.GetBytes(
            $"<< /Title {ToPdfUtf16HexString(docTitle)} /Author {ToPdfUtf16HexString("Darko Tadić")} /Subject {ToPdfUtf16HexString("Dare World Radio User Manual")} /Creator {ToPdfUtf16HexString($"Dare World Radio {LicenseContentProvider.AppVersion}")} >>");

        // Pages & Content streams
        var kids = new StringBuilder();
        for (var i = 0; i < pages.Count; i++)
        {
            var pageObjId = firstPageObj + i;
            var contentObjId = firstContentObj + i;
            kids.Append($"{pageObjId} 0 R ");

            var streamBytes = FlateCompress(Encoding.ASCII.GetBytes(pages[i].ToString()));
            objects[contentObjId] = BuildStreamObject(
                $"<< /Length {streamBytes.Length} /Filter /FlateDecode >>",
                streamBytes);

            objects[pageObjId] = Encoding.ASCII.GetBytes(FormattableString.Invariant(
                $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {pageWidth:0.##} {pageHeight:0.##}] /Resources << /Font << /F1 3 0 R >> >> /Contents {contentObjId} 0 R >>"));
        }

        objects[2] = Encoding.ASCII.GetBytes($"<< /Type /Pages /Kids [{kids}] /Count {pages.Count} >>");

        // 9: Outlines (chapter bookmarks for fast navigation in PDF viewers)
        if (bookmarks.Count > 0)
        {
            var firstBm = firstBookmarkObj;
            var lastBm = firstBookmarkObj + bookmarks.Count - 1;
            objects[9] = Encoding.ASCII.GetBytes($"<< /Type /Outlines /First {firstBm} 0 R /Last {lastBm} 0 R /Count {bookmarks.Count} >>");
            for (var i = 0; i < bookmarks.Count; i++)
            {
                var id = firstBookmarkObj + i;
                var bm = bookmarks[i];
                var destPageObj = firstPageObj + bm.PageIndex;
                var prevPart = i > 0 ? $" /Prev {id - 1} 0 R" : string.Empty;
                var nextPart = i < bookmarks.Count - 1 ? $" /Next {id + 1} 0 R" : string.Empty;
                objects[id] = Encoding.ASCII.GetBytes(FormattableString.Invariant(
                    $"<< /Title {ToPdfUtf16HexString(bm.Title)} /Parent 9 0 R{prevPart}{nextPart} /Dest [{destPageObj} 0 R /XYZ 0 {bm.Y:0.##} null] >>"));
            }
        }
        else
        {
            objects[9] = Encoding.ASCII.GetBytes("<< /Type /Outlines /Count 0 >>");
        }

        // 1: Catalog with /Lang and /ViewerPreferences /DisplayDocTitle true
        var readingOrder = isRtl ? " /Direction /R2L" : " /Direction /L2R";
        objects[1] = Encoding.ASCII.GetBytes(
            $"<< /Type /Catalog /Pages 2 0 R /Outlines 9 0 R /Lang ({EscapePdfAscii(langCode)}) /MarkInfo << /Marked true >> /ViewerPreferences << /DisplayDocTitle true{readingOrder} >> >>");

        return SerializePdf(objects, rootId: 1, infoId: 8);
    }

    private static byte[] SerializePdf(Dictionary<int, byte[]> objects, int rootId, int infoId)
    {
        using var ms = new MemoryStream();
        void WriteAscii(string s)
        {
            var b = Encoding.ASCII.GetBytes(s);
            ms.Write(b, 0, b.Length);
        }

        // PDF 1.7 header + binary marker
        ms.Write("%PDF-1.7\n%\xE2\xE3\xCF\xD3\n"u8);

        var maxId = objects.Keys.Max();
        var offsets = new long[maxId + 1];

        for (var id = 1; id <= maxId; id++)
        {
            if (!objects.TryGetValue(id, out var body)) continue;
            offsets[id] = ms.Position;
            WriteAscii($"{id} 0 obj\n");
            ms.Write(body, 0, body.Length);
            WriteAscii("\nendobj\n");
        }

        var xrefOffset = ms.Position;
        WriteAscii($"xref\n0 {maxId + 1}\n");
        WriteAscii("0000000000 65535 f \n");
        for (var id = 1; id <= maxId; id++)
        {
            WriteAscii($"{offsets[id]:D10} 00000 n \n");
        }

        WriteAscii($"trailer\n<< /Size {maxId + 1} /Root {rootId} 0 R /Info {infoId} 0 R >>\nstartxref\n{xrefOffset}\n%%EOF\n");
        return ms.ToArray();
    }

    private static byte[] BuildStreamObject(string dictHeader, byte[] streamBytes)
    {
        using var ms = new MemoryStream();
        var head = Encoding.ASCII.GetBytes(dictHeader + "\nstream\n");
        var tail = Encoding.ASCII.GetBytes("\nendstream");
        ms.Write(head, 0, head.Length);
        ms.Write(streamBytes, 0, streamBytes.Length);
        ms.Write(tail, 0, tail.Length);
        return ms.ToArray();
    }

    private static byte[] FlateCompress(byte[] input)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(input, 0, input.Length);
        }
        return output.ToArray();
    }

    private static string BuildToUnicodeCMap(SortedDictionary<ushort, (int Width1000, char OriginalChar)> usedGlyphs)
    {
        var sb = new StringBuilder();
        sb.AppendLine("/CIDInit /ProcSet findresource begin");
        sb.AppendLine("12 dict begin");
        sb.AppendLine("begincmap");
        sb.AppendLine("/CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >> def");
        sb.AppendLine("/CMapName /Adobe-Identity-UCS def");
        sb.AppendLine("/CMapType 2 def");
        sb.AppendLine("1 begincodespacerange");
        sb.AppendLine("<0000> <FFFF>");
        sb.AppendLine("endcodespacerange");

        var entries = usedGlyphs.ToList();
        const int chunk = 100;
        for (var i = 0; i < entries.Count; i += chunk)
        {
            var count = Math.Min(chunk, entries.Count - i);
            sb.AppendLine($"{count} beginbfchar");
            for (var j = 0; j < count; j++)
            {
                var kv = entries[i + j];
                sb.AppendLine($"<{kv.Key:X4}> <{(int)kv.Value.OriginalChar:X4}>");
            }
            sb.AppendLine("endbfchar");
        }

        sb.AppendLine("endcmap");
        sb.AppendLine("CMapName currentdict /CMap defineresource pop");
        sb.AppendLine("end");
        sb.AppendLine("end");
        return sb.ToString();
    }

    private static string ToPdfUtf16HexString(string text)
    {
        var bytes = Encoding.BigEndianUnicode.GetBytes(text);
        var sb = new StringBuilder(bytes.Length * 2 + 6);
        sb.Append("<FEFF");
        foreach (var b in bytes)
            sb.Append(b.ToString("X2", CultureInfo.InvariantCulture));
        sb.Append('>');
        return sb.ToString();
    }

    private static string SanitizePdfName(string name)
    {
        var sb = new StringBuilder();
        foreach (var c in name)
        {
            if (char.IsLetterOrDigit(c) || c == '-' || c == '_')
                sb.Append(c);
        }
        return sb.Length > 0 ? sb.ToString() : "EmbeddedFont";
    }

    private static string EscapePdfAscii(string s) =>
        s.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");

    private static List<string> TokenizeForWrapping(string text)
    {
        var tokens = new List<string>();
        var current = new StringBuilder();

        static bool IsCjk(char c) =>
            (c >= 0x4E00 && c <= 0x9FFF) ||
            (c >= 0x3040 && c <= 0x30FF) ||
            (c >= 0x3400 && c <= 0x4DBF) ||
            (c >= 0xFF00 && c <= 0xFFEF);

        foreach (var ch in text)
        {
            if (IsCjk(ch))
            {
                if (current.Length > 0)
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                }
                tokens.Add(ch.ToString());
            }
            else if (char.IsWhiteSpace(ch))
            {
                current.Append(ch);
                tokens.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(ch);
            }
        }
        if (current.Length > 0)
            tokens.Add(current.ToString());
        return tokens;
    }

    private sealed record EmbeddedFontData(GlyphTypeface GlyphTypeface, byte[] TtfBytes, string PostScriptName);

    private static EmbeddedFontData? ResolveEmbeddedTrueTypeFont(string langCode)
    {
        var fontsDir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        var norm = (langCode ?? "en").Trim().ToLowerInvariant();

        string[] candidates = norm.StartsWith("zh", StringComparison.Ordinal)
            ? ["msyh.ttc", "simhei.ttf", "simsun.ttc", "arial.ttf"]
            : norm.StartsWith("ja", StringComparison.Ordinal)
                ? ["YuGothR.ttc", "meiryo.ttc", "msgothic.ttc", "arial.ttf"]
                : norm.StartsWith("ar", StringComparison.Ordinal)
                    ? ["arial.ttf", "tahoma.ttf", "segoeui.ttf"]
                    : ["segoeui.ttf", "arial.ttf", "tahoma.ttf"];

        foreach (var fileName in candidates)
        {
            var fullPath = Path.Combine(fontsDir, fileName);
            if (!File.Exists(fullPath)) continue;

            try
            {
                var uri = new Uri(fullPath);
                var gtf = new GlyphTypeface(uri);
                var raw = File.ReadAllBytes(fullPath);
                var ttfBytes = fullPath.EndsWith(".ttc", StringComparison.OrdinalIgnoreCase)
                    ? ExtractFirstTtfFromTtc(raw)
                    : raw;
                if (ttfBytes is null || ttfBytes.Length < 256)
                    continue;

                var psName = Path.GetFileNameWithoutExtension(fileName);
                return new EmbeddedFontData(gtf, ttfBytes, psName);
            }
            catch
            {
                // Try next font candidate
            }
        }

        return null;
    }

    /// <summary>
    /// Extracts the first standalone TrueType (.ttf) sfnt face from a Windows TrueType Collection (.ttc)
    /// so CJK fonts (Microsoft YaHei, Yu Gothic, MS Gothic) embed cleanly in standard PDF /FontFile2 streams.
    /// </summary>
    private static byte[]? ExtractFirstTtfFromTtc(byte[] ttc)
    {
        if (ttc.Length < 16) return null;
        if (ttc[0] != (byte)'t' || ttc[1] != (byte)'t' || ttc[2] != (byte)'c' || ttc[3] != (byte)'f')
            return ttc;

        static uint ReadU32(byte[] buf, int off) =>
            ((uint)buf[off] << 24) | ((uint)buf[off + 1] << 16) | ((uint)buf[off + 2] << 8) | buf[off + 3];
        static ushort ReadU16(byte[] buf, int off) =>
            (ushort)((buf[off] << 8) | buf[off + 1]);
        static void WriteU32(byte[] buf, int off, uint val)
        {
            buf[off] = (byte)(val >> 24);
            buf[off + 1] = (byte)(val >> 16);
            buf[off + 2] = (byte)(val >> 8);
            buf[off + 3] = (byte)val;
        }

        var numFonts = ReadU32(ttc, 8);
        if (numFonts == 0) return null;

        var faceOffset = (int)ReadU32(ttc, 12);
        if (faceOffset + 12 > ttc.Length) return null;

        var numTables = ReadU16(ttc, faceOffset + 4);
        var headerSize = 12 + numTables * 16;
        if (faceOffset + headerSize > ttc.Length) return null;

        // Calculate total standalone TTF size (4-byte aligned tables)
        var totalSize = headerSize;
        var tables = new (byte[] Tag, uint Checksum, int OldOffset, int Length)[numTables];
        for (var i = 0; i < numTables; i++)
        {
            var entryOff = faceOffset + 12 + i * 16;
            var tag = new byte[4];
            Buffer.BlockCopy(ttc, entryOff, tag, 0, 4);
            var checksum = ReadU32(ttc, entryOff + 4);
            var oldOff = (int)ReadU32(ttc, entryOff + 8);
            var len = (int)ReadU32(ttc, entryOff + 12);
            if (oldOff < 0 || len < 0 || oldOff + len > ttc.Length)
                return null;
            tables[i] = (tag, checksum, oldOff, len);
            totalSize += (len + 3) & ~3;
        }

        var output = new byte[totalSize];
        // Copy 12-byte offset table
        Buffer.BlockCopy(ttc, faceOffset, output, 0, 12);

        var writeCursor = headerSize;
        for (var i = 0; i < numTables; i++)
        {
            var entryOut = 12 + i * 16;
            Buffer.BlockCopy(tables[i].Tag, 0, output, entryOut, 4);
            WriteU32(output, entryOut + 4, tables[i].Checksum);
            WriteU32(output, entryOut + 8, (uint)writeCursor);
            WriteU32(output, entryOut + 12, (uint)tables[i].Length);

            Buffer.BlockCopy(ttc, tables[i].OldOffset, output, writeCursor, tables[i].Length);
            writeCursor += (tables[i].Length + 3) & ~3;
        }

        return output;
    }

    // Arabic contextual shaping (Presentation Forms-B) + BiDi visual ordering for PDF rendering
    private static readonly Dictionary<char, (char Isolated, char Final, char Initial, char Medial)> ArabicForms = new()
    {
        ['\u0621'] = ('\uFE80', '\uFE80', '\uFE80', '\uFE80'),
        ['\u0622'] = ('\uFE81', '\uFE82', '\uFE81', '\uFE82'),
        ['\u0623'] = ('\uFE83', '\uFE84', '\uFE83', '\uFE84'),
        ['\u0624'] = ('\uFE85', '\uFE86', '\uFE85', '\uFE86'),
        ['\u0625'] = ('\uFE87', '\uFE88', '\uFE87', '\uFE88'),
        ['\u0626'] = ('\uFE89', '\uFE8A', '\uFE8B', '\uFE8C'),
        ['\u0627'] = ('\uFE8D', '\uFE8E', '\uFE8D', '\uFE8E'),
        ['\u0628'] = ('\uFE8F', '\uFE90', '\uFE91', '\uFE92'),
        ['\u0629'] = ('\uFE93', '\uFE94', '\uFE93', '\uFE94'),
        ['\u062A'] = ('\uFE95', '\uFE96', '\uFE97', '\uFE98'),
        ['\u062B'] = ('\uFE99', '\uFE9A', '\uFE9B', '\uFE9C'),
        ['\u062C'] = ('\uFE9D', '\uFE9E', '\uFE9F', '\uFEA0'),
        ['\u062D'] = ('\uFEA1', '\uFEA2', '\uFEA3', '\uFEA4'),
        ['\u062E'] = ('\uFEA5', '\uFEA6', '\uFEA7', '\uFEA8'),
        ['\u062F'] = ('\uFEA9', '\uFEAA', '\uFEA9', '\uFEAA'),
        ['\u0630'] = ('\uFEAB', '\uFEAC', '\uFEAB', '\uFEAC'),
        ['\u0631'] = ('\uFEAD', '\uFEAE', '\uFEAD', '\uFEAE'),
        ['\u0632'] = ('\uFEAF', '\uFEB0', '\uFEAF', '\uFEB0'),
        ['\u0633'] = ('\uFEB1', '\uFEB2', '\uFEB3', '\uFEB4'),
        ['\u0634'] = ('\uFEB5', '\uFEB6', '\uFEB7', '\uFEB8'),
        ['\u0635'] = ('\uFEB9', '\uFEBA', '\uFEBB', '\uFEBC'),
        ['\u0636'] = ('\uFEBD', '\uFEBE', '\uFEBF', '\uFEC0'),
        ['\u0637'] = ('\uFEC1', '\uFEC2', '\uFEC3', '\uFEC4'),
        ['\u0638'] = ('\uFEC5', '\uFEC6', '\uFEC7', '\uFEC8'),
        ['\u0639'] = ('\uFEC9', '\uFECA', '\uFECB', '\uFECC'),
        ['\u063A'] = ('\uFECD', '\uFECE', '\uFECF', '\uFED0'),
        ['\u0641'] = ('\uFED1', '\uFED2', '\uFED3', '\uFED4'),
        ['\u0642'] = ('\uFED5', '\uFED6', '\uFED7', '\uFED8'),
        ['\u0643'] = ('\uFED9', '\uFEDA', '\uFEDB', '\uFEDC'),
        ['\u0644'] = ('\uFEDD', '\uFEDE', '\uFEDF', '\uFEE0'),
        ['\u0645'] = ('\uFEE1', '\uFEE2', '\uFEE3', '\uFEE4'),
        ['\u0646'] = ('\uFEE5', '\uFEE6', '\uFEE7', '\uFEE8'),
        ['\u0647'] = ('\uFEE9', '\uFEEA', '\uFEEB', '\uFEEC'),
        ['\u0648'] = ('\uFEED', '\uFEEE', '\uFEED', '\uFEEE'),
        ['\u0649'] = ('\uFEEF', '\uFEF0', '\uFEEF', '\uFEF0'),
        ['\u064A'] = ('\uFEF1', '\uFEF2', '\uFEF3', '\uFEF4')
    };

    private static readonly HashSet<char> ArabicRightOnlyJoiners =
    [
        '\u0621', '\u0622', '\u0623', '\u0624', '\u0625', '\u0627',
        '\u0629', '\u062F', '\u0630', '\u0631', '\u0632', '\u0648', '\u0649'
    ];

    private static readonly Dictionary<char, char> ReverseArabicFormMap = BuildReverseArabicMap();

    private static Dictionary<char, char> BuildReverseArabicMap()
    {
        var map = new Dictionary<char, char>();
        foreach (var (orig, forms) in ArabicForms)
        {
            map[forms.Isolated] = orig;
            map[forms.Final] = orig;
            map[forms.Initial] = orig;
            map[forms.Medial] = orig;
        }
        return map;
    }

    private static char UnshapeArabicCharForToUnicode(char ch) =>
        ReverseArabicFormMap.TryGetValue(ch, out var orig) ? orig : ch;

    private static string ShapeArabicForVisualPdf(string logical)
    {
        if (string.IsNullOrEmpty(logical)) return logical;

        // 1. Contextual Arabic shaping
        var shaped = new StringBuilder(logical.Length);
        for (var i = 0; i < logical.Length; i++)
        {
            var ch = logical[i];
            if (!ArabicForms.TryGetValue(ch, out var forms))
            {
                shaped.Append(ch);
                continue;
            }

            var prevConnects = i > 0 && ArabicForms.ContainsKey(logical[i - 1]) && !ArabicRightOnlyJoiners.Contains(logical[i - 1]);
            var nextConnects = i + 1 < logical.Length && ArabicForms.ContainsKey(logical[i + 1]) && !ArabicRightOnlyJoiners.Contains(ch);

            var form = (prevConnects, nextConnects) switch
            {
                (true, true) => forms.Medial,
                (true, false) => forms.Final,
                (false, true) => forms.Initial,
                _ => forms.Isolated
            };
            shaped.Append(form);
        }

        // 2. Visual RTL ordering while keeping embedded LTR runs (Latin words, URLs, digits) forward
        var s = shaped.ToString();
        var runs = new List<(string Text, bool IsLtr)>();
        var buf = new StringBuilder();
        bool? currentLtr = null;

        static bool IsLtrRunChar(char c) =>
            (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') ||
            c is '@' or '/' or ':' or '.' or '-' or '_' or '+' or '%';

        foreach (var ch in s)
        {
            var isLtr = IsLtrRunChar(ch);
            if (currentLtr is not null && currentLtr.Value != isLtr)
            {
                runs.Add((buf.ToString(), currentLtr.Value));
                buf.Clear();
            }
            currentLtr = isLtr;
            buf.Append(ch);
        }
        if (buf.Length > 0 && currentLtr is not null)
            runs.Add((buf.ToString(), currentLtr.Value));

        runs.Reverse();
        var visual = new StringBuilder(s.Length);
        foreach (var (text, isLtr) in runs)
        {
            if (isLtr)
            {
                visual.Append(text);
            }
            else
            {
                for (var i = text.Length - 1; i >= 0; i--)
                {
                    var c = text[i];
                    visual.Append(c switch
                    {
                        '(' => ')',
                        ')' => '(',
                        '[' => ']',
                        ']' => '[',
                        _ => c
                    });
                }
            }
        }
        return visual.ToString();
    }

    private static byte[] BuildFallbackWinAnsiPdf(string docTitle, string langCode, IReadOnlyList<HelpTopicItem> sections)
    {
        var sb = new StringBuilder();
        sb.AppendLine("BT /F1 14 Tf 48 790 Td (" + EscapePdfAscii(docTitle) + ") Tj ET");
        var contentBytes = FlateCompress(Encoding.ASCII.GetBytes(sb.ToString()));
        var objects = new Dictionary<int, byte[]>
        {
            [1] = Encoding.ASCII.GetBytes($"<< /Type /Catalog /Pages 2 0 R /Lang ({EscapePdfAscii(langCode)}) >>"),
            [2] = Encoding.ASCII.GetBytes("<< /Type /Pages /Kids [4 0 R] /Count 1 >>"),
            [3] = Encoding.ASCII.GetBytes("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"),
            [4] = Encoding.ASCII.GetBytes("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 3 0 R >> >> /Contents 5 0 R >>"),
            [5] = BuildStreamObject($"<< /Length {contentBytes.Length} /Filter /FlateDecode >>", contentBytes),
            [6] = Encoding.ASCII.GetBytes($"<< /Title ({EscapePdfAscii(docTitle)}) /Author (Darko Tadic) >>")
        };
        return SerializePdf(objects, rootId: 1, infoId: 6);
    }
}
