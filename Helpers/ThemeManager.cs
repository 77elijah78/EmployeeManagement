using System.Drawing.Text;

namespace EmployeeManagement.Helpers;

/// <summary>Classic light theme — light gray page, white surfaces, dark text, classic Office-blue accent.</summary>
public static class ThemeManager
{
    // ── Backgrounds ───────────────────────────────────────────
    public static readonly Color BackDark       = Color.FromArgb(241, 243, 246);
    public static readonly Color BackMedium     = Color.FromArgb(255, 255, 255);
    public static readonly Color BackCard        = Color.FromArgb(255, 255, 255);
    public static readonly Color BackCardHover   = Color.FromArgb(229, 231, 236);
    public static readonly Color BackInput       = Color.FromArgb(255, 255, 255);
    public static readonly Color BackSurface     = Color.FromArgb(248, 249, 251);

    // ── Row outcome tints (grids that report validation) ──
    /// <summary>Row that failed validation.</summary>
    public static readonly Color BackError       = Color.FromArgb(253, 236, 236);
    /// <summary>Row flagged as a duplicate — a warning, not a failure.</summary>
    public static readonly Color BackWarn        = Color.FromArgb(255, 246, 224);
    /// <summary>Zebra stripe for alternating rows.</summary>
    public static readonly Color BackRowAlt      = Color.FromArgb(248, 249, 251);

    /// <summary>Table header and row-number gutter. A shade darker than a row so the header
    /// reads as a separate surface without needing a heavy border.</summary>
    public static readonly Color GridHeader      = Color.FromArgb(233, 235, 239);

    // ── Accent ────────────────────────────────────────────────
    public static readonly Color Accent          = Color.FromArgb(46, 117, 182);
    public static readonly Color AccentHover     = Color.FromArgb(58, 134, 200);
    public static readonly Color AccentDeep      = Color.FromArgb(31, 78, 121);

    // ── Status ────────────────────────────────────────────────
    public static readonly Color Success         = Color.FromArgb(84, 130, 53);
    public static readonly Color Warning         = Color.FromArgb(191, 144, 0);
    public static readonly Color Danger          = Color.FromArgb(192, 0, 0);

    // ── Text ──────────────────────────────────────────────────
    public static readonly Color TextPrimary     = Color.FromArgb(31, 31, 31);
    public static readonly Color TextSecondary   = Color.FromArgb(89, 89, 89);
    public static readonly Color TextMuted       = Color.FromArgb(138, 138, 138);

    // ── Borders ───────────────────────────────────────────────
    public static readonly Color Border          = Color.FromArgb(212, 212, 212);
    public static readonly Color BorderLight     = Color.FromArgb(228, 228, 228);

    /// <summary>
    /// Border for interactive inputs and selectors. A shade darker than <see cref="Border"/>
    /// because those controls are drawn by hand: without a deliberate line they read as
    /// a hole in the page rather than a field you can click.
    /// </summary>
    public static readonly Color InputBorder     = Color.FromArgb(166, 172, 180);

    public static readonly Color Transparent     = Color.Transparent;

    // ── Category colours ──────────────────────────────────────
    public static readonly Color CatBlue    = Color.FromArgb(46, 117, 182);
    public static readonly Color CatPurple  = Color.FromArgb(112, 48, 160);
    public static readonly Color CatGreen   = Color.FromArgb(84, 130, 53);
    public static readonly Color CatOrange  = Color.FromArgb(237, 125, 49);
    public static readonly Color CatPink    = Color.FromArgb(192, 80, 124);
    public static readonly Color CatCyan    = Color.FromArgb(31, 122, 140);

    // ── Custom Font ───────────────────────────────────────────
    private static PrivateFontCollection? _fontCollection;
    private static string _fontFamily = "Segoe UI"; // fallback

    // ── Fonts ─────────────────────────────────────────────────
    public static Font HeadingLarge  = null!;
    public static Font HeadingMedium = null!;
    public static Font Body          = null!;
    public static Font BodyBold      = null!;
    public static Font Small         = null!;
    public static Font SmallBold     = null!;
    public static Font Tiny          = null!;
    public static Font IconFont      = null!;

    /// <summary>
    /// Call this at app startup. Loads custom Persian font if the file exists.
    ///
    /// HOW TO USE:
    ///   1. Download a Persian font (.ttf) — e.g., Vazirmatn, IRANSans, Yekan, Samim
    ///   2. Put the .ttf file in: Assets/PersianFont.ttf (next to the .exe)
    ///   3. That's it — the app loads it automatically
    ///
    /// The font file path can also be set via:
    ///   ThemeManager.Initialize("C:\path\to\MyFont.ttf");
    /// </summary>
    public static void Initialize(string? customFontPath = null)
    {
        // Try to load custom font
        var fontPath = customFontPath
            ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "PersianFont.ttf");

        if (File.Exists(fontPath))
        {
            try
            {
                _fontCollection = new PrivateFontCollection();
                _fontCollection.AddFontFile(fontPath);
                _fontFamily = _fontCollection.Families[0].Name;
            }
            catch
            {
                _fontFamily = "Segoe UI"; // fallback if font fails
            }
        }

        // Create all font sizes using the loaded family
        string f = _fontFamily;
        HeadingLarge  = new Font(f, 22F, FontStyle.Bold);
        HeadingMedium = new Font(f, 15F, FontStyle.Bold);
        Body          = new Font(f, 11F, FontStyle.Regular);
        BodyBold      = new Font(f, 11F, FontStyle.Bold);
        Small         = new Font(f, 9.5F, FontStyle.Regular);
        SmallBold     = new Font(f, 9.5F, FontStyle.Bold);
        Tiny          = new Font(f, 8.5F, FontStyle.Regular);
        IconFont      = new Font("Segoe UI Symbol", 14F, FontStyle.Regular);
    }

    /// <summary>Get the name of the currently loaded font family.</summary>
    public static string CurrentFontFamily => _fontFamily;

    public static System.Drawing.Drawing2D.GraphicsPath RoundRect(Rectangle r, int radius)
    {
        var path = new System.Drawing.Drawing2D.GraphicsPath();
        int d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void StyleForm(Form form)
    {
        form.BackColor = BackDark;
        form.ForeColor = TextPrimary;
        form.Font = Body;
    }
}
