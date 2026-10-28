using System.Drawing.Imaging;

namespace EmployeeManagement.Helpers;

/// <summary>
/// Vertical centring for hand-painted text.
/// <para>
/// Both GDI (TextRenderer) and GDI+ centre a text <i>line box</i>, which carries the
/// font's leading above the cap height and its descent below the baseline, so the
/// glyphs land below the middle of the box. How far below depends entirely on the
/// font: a UI font such as Segoe UI sits around 2px low at 11pt, while a Persian
/// display font with a 1.76em line box (B Titr) carries most of its extra space as
/// air. The bias is therefore measured per font at startup instead of being a
/// constant, so dropping a different .ttf into <c>Assets</c> needs no code change.
/// </para>
/// <para>
/// It is measured as the median over a small sample of the shapes this app actually
/// shows — Persian words with tall letters and deep descenders, plus their Latin
/// equivalents — rather than from one string, because a single sample with unusually
/// tall or unusually shallow glyphs biases the result either way.
/// </para>
/// </summary>
public static class TextLayout
{
    private static readonly string[] Samples =
    [
        "کارمندان", "دپارتمان", "ورود", "ذخیره تغییرات",
        "نام و نام خانوادگی", "گزارش حضور و غیاب", "Sign in", "Export to Excel",
    ];

    private static readonly Dictionary<Font, Metrics> Cache = [];
    private static readonly object Sync = new();

    private readonly record struct Metrics(int LineHeight, int InkBias);

    /// <summary>Height of one line of <paramref name="font"/> as GDI lays it out.</summary>
    public static int LineHeight(Font font) => Get(font).LineHeight;

    /// <summary>Pixels to raise the line box by so the glyphs sit in the middle of the box.</summary>
    public static int OpticalOffset(string text, Font font)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        return Get(font).InkBias;
    }

    /// <summary>
    /// GDI lays mixed Persian/Latin text in reading order unless it is explicitly told
    /// the paragraph is right-to-left; without this flag trailing punctuation (., :)
    /// jumps to the start of the line. Any Arabic-script character marks the text RTL.
    /// </summary>
    public static TextFormatFlags RtlFlags(string? text)
        => !string.IsNullOrEmpty(text) && text.Any(c => c is >= '\u0590' and <= '\u08FF')
            ? TextFormatFlags.RightToLeft : TextFormatFlags.Default;

    /// <summary>Draws <paramref name="text"/> optically centred in <paramref name="rect"/>.</summary>
    public static void DrawCentered(Graphics g, string text, Font font, Color color, Rectangle rect,
        TextFormatFlags flags = TextFormatFlags.HorizontalCenter, bool ellipsis = true)
    {
        text = PersianDigits.ToPersian(text);
        if (string.IsNullOrEmpty(text)) return;
        rect.Offset(0, -OpticalOffset(text, font));
        if (ellipsis) flags |= TextFormatFlags.EndEllipsis;
        TextRenderer.DrawText(g, text, font, rect, color,
            flags | RtlFlags(text) | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
            | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
    }

    /// <summary>Width the text needs on one line, in the same metric <see cref="DrawCentered"/> paints with.</summary>
    public static Size MeasureOneLine(string text, Font font)
        => TextRenderer.MeasureText(PersianDigits.ToPersian(text), font, new Size(10000, 10000),
            RtlFlags(text) | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

    /// <summary>Size the text needs when it may wrap inside <paramref name="width"/>.</summary>
    public static Size MeasureWrapped(string text, Font font, int width)
        => TextRenderer.MeasureText(PersianDigits.ToPersian(text), font, new Size(Math.Max(1, width), 10000),
            RtlFlags(text) | TextFormatFlags.NoPadding | TextFormatFlags.WordBreak);

    private static Metrics Get(Font font)
    {
        lock (Sync)
        {
            if (Cache.TryGetValue(font, out var m)) return m;
            m = Measure(font);
            Cache[font] = m;
            return m;
        }
    }

    private static Metrics Measure(Font font)
    {
        int line = TextRenderer.MeasureText("Agqy", font, new Size(10000, 10000),
            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Height;

        // One band per sample: render the text centred in the band, then see how far
        // its ink sits below the middle of that band.
        int band = Math.Max(line * 3, 24);
        const int width = 320;
        using var bmp = new Bitmap(width, band * Samples.Length, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.White);
            for (int i = 0; i < Samples.Length; i++)
                TextRenderer.DrawText(g, Samples[i], font, new Rectangle(0, i * band, width, band), Color.Black,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                    | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        var skews = new List<int>(Samples.Length);
        for (int i = 0; i < Samples.Length; i++)
        {
            var (top, bottom) = InkRows(bmp, i * band, band);
            if (top < 0) continue;
            skews.Add((top + bottom) / 2 - (band - 1) / 2);
        }
        if (skews.Count == 0) return new Metrics(line, 0);
        skews.Sort();
        int bias = skews[skews.Count / 2];
        return new Metrics(line, Math.Clamp(bias, 0, line));
    }

    /// <summary>First and last row of dark pixels inside one horizontal band.</summary>
    private static (int Top, int Bottom) InkRows(Bitmap bmp, int bandTop, int bandHeight)
    {
        var data = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
        int stride = data.Stride;
        var row = new byte[stride];
        int top = -1, bottom = -1;
        try
        {
            for (int y = bandTop; y < bandTop + bandHeight; y++)
            {
                System.Runtime.InteropServices.Marshal.Copy(new IntPtr(data.Scan0.ToInt64() + (long)y * stride), row, 0, stride);
                bool ink = false;
                for (int x = 0; x < bmp.Width && !ink; x++)
                {
                    int b = row[x * 3];       // Format24bppRgb is BGR
                    int g = row[x * 3 + 1];
                    int r = row[x * 3 + 2];
                    ink = r < 200 && g < 200 && b < 200;
                }
                if (ink) { if (top < 0) top = y - bandTop; bottom = y - bandTop; }
            }
        }
        finally { bmp.UnlockBits(data); }
        return (top, bottom);
    }
}
