using System.Drawing.Text;
using System.Runtime.InteropServices;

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
    // Muted text still needs enough contrast to be readable at the app's compact caption sizes.
    public static readonly Color TextMuted       = Color.FromArgb(112, 112, 112);

    // ── Borders ───────────────────────────────────────────────
    public static readonly Color Border          = Color.FromArgb(192, 198, 206);
    public static readonly Color BorderLight     = Color.FromArgb(218, 222, 228);

    /// <summary>
    /// Border for interactive inputs and selectors. A shade darker than <see cref="Border"/>
    /// because those controls are drawn by hand: without a deliberate line they read as
    /// a hole in the page rather than a field you can click.
    /// </summary>
    public static readonly Color InputBorder     = Color.FromArgb(144, 153, 164);

    public static readonly Color Transparent     = Color.Transparent;

    // ── Category colours ──────────────────────────────────────
    public static readonly Color CatBlue    = Color.FromArgb(46, 117, 182);
    public static readonly Color CatPurple  = Color.FromArgb(112, 48, 160);
    public static readonly Color CatGreen   = Color.FromArgb(84, 130, 53);
    public static readonly Color CatOrange  = Color.FromArgb(237, 125, 49);
    public static readonly Color CatPink    = Color.FromArgb(192, 80, 124);
    public static readonly Color CatCyan    = Color.FromArgb(31, 122, 140);

    // ── Typography ─────────────────────────────────────────────
    // Segoe UI is a legible Windows UI face with Arabic-script fallback. The old bundled
    // Titr Bold2 display face was being used for every field and grid cell; keep decorative
    // fonts out of body copy. IranYekan is used for headings when supplied/installed.
    private const string BodyFontFamily = "Segoe UI";
    private const string EmbeddedIranYekanTtf = "EmployeeManagement.Assets.IranYekan.ttf";
    private const string EmbeddedIranYekanOtf = "EmployeeManagement.Assets.IranYekan.otf";
    private static PrivateFontCollection? _headingFontCollection;
    private static FontFamily? _privateHeadingFontFamily;
    // GDI+ keeps this pointer for the lifetime of the private collection.
    private static IntPtr _headingFontMemory;
    private static string _fontFamily = BodyFontFamily;
    private static string _headingFontFamily = BodyFontFamily;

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
    /// Call this at app startup. Body text uses a readable system UI font; headings use an
    /// optional IranYekan font from the supplied path, the Assets folder, an embedded resource,
    /// or an installed font. Segoe UI is the fallback until an IranYekan file is provided.
    /// </summary>
    public static void Initialize(string? customHeadingFontPath = null)
    {
        DisposeFonts();
        ReleaseHeadingFont();

        _fontFamily = BodyFontFamily;
        _headingFontFamily = ResolveHeadingFont(customHeadingFontPath) ?? BodyFontFamily;

        HeadingLarge  = _privateHeadingFontFamily is null
            ? new Font(_headingFontFamily, 22F, FontStyle.Bold)
            : new Font(_privateHeadingFontFamily, 22F, FontStyle.Bold);
        HeadingMedium = _privateHeadingFontFamily is null
            ? new Font(_headingFontFamily, 16F, FontStyle.Bold)
            : new Font(_privateHeadingFontFamily, 16F, FontStyle.Bold);
        Body          = new Font(_fontFamily, 11.5F, FontStyle.Regular);
        BodyBold      = new Font(_fontFamily, 11.5F, FontStyle.Bold);
        Small         = new Font(_fontFamily, 10F, FontStyle.Regular);
        SmallBold     = new Font(_fontFamily, 10F, FontStyle.Bold);
        Tiny          = new Font(_fontFamily, 9F, FontStyle.Regular);
        IconFont      = new Font("Segoe UI Symbol", 14F, FontStyle.Regular);
    }

    private static string? ResolveHeadingFont(string? customHeadingFontPath)
    {
        string assets = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets");
        string?[] fontPaths =
        [
            customHeadingFontPath,
            Path.Combine(assets, "IranYekan.ttf"),
            Path.Combine(assets, "IranYekan.otf"),
        ];

        foreach (string? fontPath in fontPaths)
        {
            if (string.IsNullOrWhiteSpace(fontPath) || !File.Exists(fontPath)) continue;
            string? family = TryLoadHeadingFontFile(fontPath);
            if (family is not null) return family;
        }

        string? embeddedFamily = TryLoadEmbeddedHeadingFont(EmbeddedIranYekanTtf)
                              ?? TryLoadEmbeddedHeadingFont(EmbeddedIranYekanOtf);
        if (embeddedFamily is not null) return embeddedFamily;

        try
        {
            using var installed = new InstalledFontCollection();
            return installed.Families
                .FirstOrDefault(f => f.Name.Contains("IranYekan", StringComparison.OrdinalIgnoreCase))?.Name;
        }
        catch
        {
            return null;
        }
    }

    private static string? TryLoadHeadingFontFile(string path)
    {
        PrivateFontCollection? collection = null;
        try
        {
            collection = new PrivateFontCollection();
            collection.AddFontFile(path);
            FontFamily? loadedFamily = collection.Families.FirstOrDefault();
            string? family = loadedFamily?.Name;
            if (string.IsNullOrWhiteSpace(family) || loadedFamily is null)
            {
                collection.Dispose();
                return null;
            }

            _headingFontCollection = collection;
            _privateHeadingFontFamily = loadedFamily;
            return family;
        }
        catch
        {
            collection?.Dispose();
            return null;
        }
    }

    /// <summary>Loads an optional embedded IranYekan font for single-file publishing.</summary>
    private static string? TryLoadEmbeddedHeadingFont(string resourceName)
    {
        using Stream? resource = typeof(ThemeManager).Assembly.GetManifestResourceStream(resourceName);
        if (resource is null) return null;

        using var streamCopy = new MemoryStream();
        resource.CopyTo(streamCopy);
        byte[] fontBytes = streamCopy.ToArray();
        if (fontBytes.Length == 0) return null;

        var collection = new PrivateFontCollection();
        IntPtr memory = Marshal.AllocHGlobal(fontBytes.Length);
        try
        {
            Marshal.Copy(fontBytes, 0, memory, fontBytes.Length);
            collection.AddMemoryFont(memory, fontBytes.Length);
            FontFamily? loadedFamily = collection.Families.FirstOrDefault();
            string? family = loadedFamily?.Name;
            if (string.IsNullOrWhiteSpace(family) || loadedFamily is null)
            {
                collection.Dispose();
                Marshal.FreeHGlobal(memory);
                return null;
            }

            _headingFontCollection = collection;
            _privateHeadingFontFamily = loadedFamily;
            _headingFontMemory = memory;
            return family;
        }
        catch
        {
            collection.Dispose();
            Marshal.FreeHGlobal(memory);
            return null;
        }
    }

    private static void DisposeFonts()
    {
        HeadingLarge?.Dispose();
        HeadingMedium?.Dispose();
        Body?.Dispose();
        BodyBold?.Dispose();
        Small?.Dispose();
        SmallBold?.Dispose();
        Tiny?.Dispose();
        IconFont?.Dispose();
    }

    private static void ReleaseHeadingFont()
    {
        _headingFontCollection?.Dispose();
        _headingFontCollection = null;
        _privateHeadingFontFamily = null;
        if (_headingFontMemory == IntPtr.Zero) return;
        Marshal.FreeHGlobal(_headingFontMemory);
        _headingFontMemory = IntPtr.Zero;
    }

    /// <summary>Get the readable system family used for body text.</summary>
    public static string CurrentFontFamily => _fontFamily;

    /// <summary>Get the optional family used for headings.</summary>
    public static string CurrentHeadingFontFamily => _headingFontFamily;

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
