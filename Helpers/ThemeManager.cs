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
    private const string EmbeddedFontResource = "EmployeeManagement.Assets.PersianFont.ttf";
    private static PrivateFontCollection? _fontCollection;
    // Keep the memory passed to GDI+ alive for as long as its private font collection is alive.
    private static IntPtr _fontMemory;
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
    /// Call this at app startup. Loads the font from a custom path, the normal Assets folder,
    /// or the embedded project resource (which is available in single-file publish).
    /// </summary>
    public static void Initialize(string? customFontPath = null)
    {
        // Release the old collection before its backing memory in case Initialize is called again.
        _fontCollection?.Dispose();
        _fontCollection = new PrivateFontCollection();
        if (_fontMemory != IntPtr.Zero)
        {
            Marshal.FreeHGlobal(_fontMemory);
            _fontMemory = IntPtr.Zero;
        }
        _fontFamily = "Segoe UI";

        try
        {
            string deployedFont = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "PersianFont.ttf");
            string?[] fontPaths = [customFontPath, deployedFont];
            bool loaded = false;

            foreach (var fontPath in fontPaths)
            {
                if (string.IsNullOrWhiteSpace(fontPath) || !File.Exists(fontPath)) continue;
                try
                {
                    _fontCollection.AddFontFile(fontPath);
                    if (_fontCollection.Families.Length > 0)
                    {
                        loaded = true;
                        break;
                    }
                }
                catch
                {
                    // An invalid external path should not prevent using the bundled project font.
                }
            }

            if (!loaded) loaded = TryLoadEmbeddedFont();
            if (loaded && _fontCollection.Families.Length > 0)
                _fontFamily = _fontCollection.Families[0].Name;
        }
        catch
        {
            _fontFamily = "Segoe UI"; // fallback if the custom or bundled font fails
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

    /// <summary>Loads the embedded TTF without requiring a sidecar file beside the executable.</summary>
    private static bool TryLoadEmbeddedFont()
    {
        using Stream? resource = typeof(ThemeManager).Assembly.GetManifestResourceStream(EmbeddedFontResource);
        if (resource is null) return false;

        using var streamCopy = new MemoryStream();
        resource.CopyTo(streamCopy);
        byte[] fontBytes = streamCopy.ToArray();
        if (fontBytes.Length == 0) return false;

        IntPtr memory = Marshal.AllocHGlobal(fontBytes.Length);
        try
        {
            Marshal.Copy(fontBytes, 0, memory, fontBytes.Length);
            _fontCollection!.AddMemoryFont(memory, fontBytes.Length);
            _fontMemory = memory;
            return _fontCollection.Families.Length > 0;
        }
        catch
        {
            // If GDI+ accepted the pointer but could not enumerate the family, release the
            // collection before releasing its backing bytes so there is no dangling font buffer.
            try { _fontCollection?.Dispose(); } catch { }
            _fontCollection = new PrivateFontCollection();
            _fontMemory = IntPtr.Zero;
            Marshal.FreeHGlobal(memory);
            return false;
        }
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
