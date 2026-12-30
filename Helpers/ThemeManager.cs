using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace EmployeeManagement.Helpers;

/// <summary>Modern Persian light theme with soft surfaces, slate text, and a clear blue accent.</summary>
public static class ThemeManager
{
    // ── Backgrounds ───────────────────────────────────────────
    // BackDark is the legacy name for the application page surface. Keep every tab on the
    // same quiet near-white canvas as the dashboard instead of introducing a second blue tint.
    public static readonly Color BackDark       = Color.FromArgb(248, 250, 253);
    public static readonly Color BackMedium     = Color.FromArgb(255, 255, 255);
    public static readonly Color BackCard        = Color.FromArgb(255, 255, 255);
    public static readonly Color BackCardHover   = Color.FromArgb(239, 246, 255);
    public static readonly Color BackInput       = Color.FromArgb(255, 255, 255);
    public static readonly Color BackSurface     = Color.FromArgb(248, 250, 253);
    public static readonly Color BackSidebar     = Color.FromArgb(248, 250, 252);
    public static readonly Color BackHeader      = Color.FromArgb(255, 255, 255);

    // ── Navigation rail ───────────────────────────────────────
    public static readonly Color Sidebar          = Color.FromArgb(255, 255, 255); // #FFFFFF
    public static readonly Color SidebarHover     = Color.FromArgb(239, 246, 255); // #EFF6FF
    public static readonly Color SidebarPressed   = Color.FromArgb(219, 234, 254); // #DBEAFE
    public static readonly Color SidebarText      = Color.FromArgb(30, 41, 59);    // #1E293B
    public static readonly Color SidebarMuted     = Color.FromArgb(100, 116, 139); // #64748B
    public static readonly Color SidebarBorder    = Color.FromArgb(226, 232, 240); // #E2E8F0

    // ── Row outcome tints (grids that report validation) ──
    /// <summary>Row that failed validation.</summary>
    public static readonly Color BackError       = Color.FromArgb(253, 236, 236);
    /// <summary>Row flagged as a duplicate — a warning, not a failure.</summary>
    public static readonly Color BackWarn        = Color.FromArgb(255, 246, 224);
    /// <summary>Zebra stripe for alternating rows.</summary>
    public static readonly Color BackRowAlt      = Color.FromArgb(248, 249, 251);

    /// <summary>Table header and row-number gutter. A shade darker than a row so the header
    /// reads as a separate surface without needing a heavy border.</summary>
    public static readonly Color GridHeader      = Color.FromArgb(237, 241, 248);

    // ── Accent ────────────────────────────────────────────────
    public static readonly Color Accent          = Color.FromArgb(37, 99, 235);   // #2563EB
    // A darker hover keeps primary actions formal and avoids a bright, playful glow.
    public static readonly Color AccentHover     = Color.FromArgb(29, 78, 216);   // #1D4ED8
    public static readonly Color AccentDeep      = Color.FromArgb(30, 58, 138);   // #1E3A8A
    public static readonly Color AccentSoft      = Color.FromArgb(239, 246, 255); // #EFF6FF

    // ── Status ────────────────────────────────────────────────
    public static readonly Color Success         = Color.FromArgb(22, 163, 74);
    public static readonly Color Warning         = Color.FromArgb(217, 119, 6);
    public static readonly Color Danger          = Color.FromArgb(220, 38, 38);

    // ── Text ──────────────────────────────────────────────────
    public static readonly Color TextPrimary     = Color.FromArgb(15, 23, 42);
    public static readonly Color TextSecondary   = Color.FromArgb(71, 85, 105);
    // Muted text still needs enough contrast to be readable at the app's compact caption sizes.
    public static readonly Color TextMuted       = Color.FromArgb(100, 116, 139);

    // ── Borders ───────────────────────────────────────────────
    // Cool slate outlines keep inputs quiet; the blue focus ring matches the action accent.
    public static readonly Color Border          = Color.FromArgb(203, 213, 225); // #CBD5E1
    public static readonly Color BorderLight     = Color.FromArgb(226, 232, 240); // #E2E8F0
    public static readonly Color InputBorder     = Color.FromArgb(148, 163, 184); // #94A3B8
    public static readonly Color InputFocusBorder = AccentDeep;

    // ── Button states ──────────────────────────────────────────
    // Secondary buttons use quiet blue-gray surfaces rather than a generic gray flash. The
    // result feels deliberate next to the formal input borders and gives every hover/pressed
    // state a clear edge without a heavy black outline.
    public static readonly Color ButtonSecondaryHover          = Color.FromArgb(241, 245, 249); // #F1F5F9
    public static readonly Color ButtonSecondaryPressed        = Color.FromArgb(226, 232, 240); // #E2E8F0
    public static readonly Color ButtonSecondaryHoverBorder    = Color.FromArgb(100, 116, 139); // #64748B
    public static readonly Color ButtonSecondaryPressedBorder  = AccentDeep;
    public static readonly Color ButtonDisabled                = Color.FromArgb(241, 245, 249); // #F1F5F9
    public static readonly Color ButtonSelected                = AccentSoft;

    public static readonly Color Transparent     = Color.Transparent;

    // ── Category colours ──────────────────────────────────────
    public static readonly Color CatBlue    = Color.FromArgb(46, 117, 182);
    public static readonly Color CatPurple  = Color.FromArgb(112, 48, 160);
    public static readonly Color CatGreen   = Color.FromArgb(84, 130, 53);
    public static readonly Color CatOrange  = Color.FromArgb(237, 125, 49);
    public static readonly Color CatPink    = Color.FromArgb(192, 80, 124);
    public static readonly Color CatCyan    = Color.FromArgb(31, 122, 140);

    // ── Typography ─────────────────────────────────────────────
    // The interface is Persian, so the whole app is set in Yekan: B Yekan+ ships in Assets
    // and is loaded from there at startup, with an installed Yekan as the next choice and
    // Segoe UI only as the last resort for a machine that has neither. Segoe UI has no
    // Persian of its own, so Arabic-script text renders through a substitution face whose
    // metrics none of this theme's layout was measured against.
    private const string FallbackFontFamily = "Segoe UI";
    private const string EmbeddedIranYekanTtf = "EmployeeManagement.Assets.IranYekan.ttf";
    private const string EmbeddedIranYekanOtf = "EmployeeManagement.Assets.IranYekan.otf";
    private const string EmbeddedYekanRegular = "EmployeeManagement.Assets.BYekanRegular.ttf";
    private const string EmbeddedYekanBold = "EmployeeManagement.Assets.BYekanBold.ttf";

    /// <summary>
    /// App font files looked for in the Assets folder beside the executable, in order.
    /// The regular face comes before the bold one so that if GDI+ keeps them as separate
    /// families, the first — the plain face every label and field is built from — is the
    /// one the theme binds to.
    /// </summary>
    private static readonly string[] AppFontFileNames =
    [
        "BYekan+.ttf",
        "BYekan+ Bold.ttf",
        "IranYekan.ttf",
        "IranYekan.otf",
    ];

    /// <summary>The same faces compiled into the assembly, for a single-file publish.</summary>
    private static readonly string[] AppFontResourceNames =
    [
        EmbeddedYekanRegular,
        EmbeddedYekanBold,
        EmbeddedIranYekanTtf,
        EmbeddedIranYekanOtf,
    ];

    private static PrivateFontCollection? _fontCollection;
    private static FontFamily? _privateFontFamily;
    // GDI+ reads a memory font straight out of the pointer it was handed, so every block
    // stays allocated until the collection that owns it is released.
    private static readonly List<IntPtr> _fontMemory = [];
    private static string _fontFamily = FallbackFontFamily;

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
    /// Call this at app startup. Every face in the theme is built from one family — Yekan —
    /// resolved from the supplied path, the Assets folder beside the executable, the copies
    /// compiled into the assembly, or an installed Yekan face. Segoe UI is used only when
    /// none of those exist.
    /// </summary>
    public static void Initialize(string? customFontPath = null)
    {
        DisposeFonts();
        ReleaseAppFont();

        _fontFamily = ResolveAppFont(customFontPath) ?? FallbackFontFamily;

        HeadingLarge  = CreateFont(22F, FontStyle.Bold);
        HeadingMedium = CreateFont(16F, FontStyle.Bold);
        Body          = CreateFont(11.5F, FontStyle.Regular);
        BodyBold      = CreateFont(11.5F, FontStyle.Bold);
        Small         = CreateFont(10F, FontStyle.Regular);
        SmallBold     = CreateFont(10F, FontStyle.Bold);
        Tiny          = CreateFont(9F, FontStyle.Regular);
        // Symbol face for the glyph buttons; it is a system font and stays one.
        IconFont      = new Font("Segoe UI Symbol", 14F, FontStyle.Regular);
    }

    /// <summary>
    /// Builds a font in the app's family at <paramref name="size"/>. Callers that need a face
    /// the theme does not ship one of should come through here rather than naming a family
    /// themselves: it is the only way to get a private (file-loaded) family onto the screen.
    /// </summary>
    public static Font CreateFont(float size, FontStyle style = FontStyle.Regular)
    {
        if (_privateFontFamily is not { } family) return new Font(_fontFamily, size, style);

        try
        {
            return new Font(family, size, style);
        }
        catch (ArgumentException)
        {
            // A private collection holds only the faces added to it, and GDI+ refuses a style
            // it has no face for rather than synthesising one the way it can for a system
            // family. B Yekan+ ships a real bold, so this only fires if the bold file was
            // missing: degrade to regular instead of taking the app down at startup.
            return new Font(family, size, FontStyle.Regular);
        }
    }

    /// <summary>
    /// Finds the app's Persian family. Every face found goes into one <see cref="PrivateFontCollection"/>
    /// so that GDI+ can bind the real bold face instead of faking one; returns null when no
    /// Yekan is available anywhere.
    /// </summary>
    private static string? ResolveAppFont(string? customFontPath)
    {
        string assets = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets");

        var files = new List<string>();
        if (!string.IsNullOrWhiteSpace(customFontPath)) files.Add(customFontPath);
        foreach (string name in AppFontFileNames) files.Add(Path.Combine(assets, name));

        bool loaded = false;
        foreach (string file in files)
        {
            if (File.Exists(file)) loaded |= TryAddFontFile(file);
        }

        // Only reach for the embedded copies when no file was available — otherwise the same
        // face would be loaded twice and the second one would win the family lookup.
        if (!loaded)
        {
            foreach (string resource in AppFontResourceNames) loaded |= TryAddEmbeddedFont(resource);
        }

        if (loaded && _fontCollection is { } collection && collection.Families.Length > 0)
        {
            FontFamily family = collection.Families
                .FirstOrDefault(f => f.Name.Contains("Yekan", StringComparison.OrdinalIgnoreCase))
                ?? collection.Families[0];
            _privateFontFamily = family;
            return family.Name;
        }

        return FindInstalledYekan();
    }

    private static bool TryAddFontFile(string path)
    {
        try
        {
            _fontCollection ??= new PrivateFontCollection();
            _fontCollection.AddFontFile(path);
            return true;
        }
        catch { return false; }
    }

    /// <summary>Loads an app font compiled into the assembly, for single-file publishing.</summary>
    private static bool TryAddEmbeddedFont(string resourceName)
    {
        using Stream? resource = typeof(ThemeManager).Assembly.GetManifestResourceStream(resourceName);
        if (resource is null) return false;

        using var streamCopy = new MemoryStream();
        resource.CopyTo(streamCopy);
        byte[] fontBytes = streamCopy.ToArray();
        if (fontBytes.Length == 0) return false;

        IntPtr memory = IntPtr.Zero;
        try
        {
            _fontCollection ??= new PrivateFontCollection();
            memory = Marshal.AllocHGlobal(fontBytes.Length);
            Marshal.Copy(fontBytes, 0, memory, fontBytes.Length);
            _fontCollection.AddMemoryFont(memory, fontBytes.Length);
            _fontMemory.Add(memory);
            return true;
        }
        catch
        {
            if (memory != IntPtr.Zero) Marshal.FreeHGlobal(memory);
            return false;
        }
    }

    /// <summary>An installed Yekan, for machines where the font ships with Windows.</summary>
    private static string? FindInstalledYekan()
    {
        try
        {
            using var installed = new InstalledFontCollection();
            return installed.Families
                .FirstOrDefault(f => f.Name.Contains("Yekan", StringComparison.OrdinalIgnoreCase))?.Name;
        }
        catch
        {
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

    private static void ReleaseAppFont()
    {
        _fontCollection?.Dispose();
        _fontCollection = null;
        _privateFontFamily = null;
        foreach (IntPtr block in _fontMemory) Marshal.FreeHGlobal(block);
        _fontMemory.Clear();
    }

    /// <summary>Get the family every face in the theme is built from.</summary>
    public static string CurrentFontFamily => _fontFamily;

    /// <summary>
    /// Headings are set in the same Yekan family as everything else, so this is
    /// <see cref="CurrentFontFamily"/>. Kept for callers that ask for it by the old name.
    /// </summary>
    public static string CurrentHeadingFontFamily => _fontFamily;

    public static System.Drawing.Drawing2D.GraphicsPath RoundRect(Rectangle r, int radius)
        => RoundRect((RectangleF)r, radius);

    /// <summary>
    /// Floating-point rounded bounds preserve fractional outline strokes. In particular, a
    /// 1.5px input outline is centred at a 0.75px inset rather than being rounded to a visually
    /// uneven one- or two-pixel edge.
    /// </summary>
    public static System.Drawing.Drawing2D.GraphicsPath RoundRect(RectangleF r, float radius)
    {
        var path = new System.Drawing.Drawing2D.GraphicsPath();
        float d = Math.Min(radius * 2F, Math.Min(r.Width, r.Height));
        if (d <= 0F)
        {
            path.AddRectangle(r);
            return path;
        }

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
