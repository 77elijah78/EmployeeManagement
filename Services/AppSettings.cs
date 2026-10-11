namespace EmployeeManagement.Services;

public static class AppSettings
{
    // ── Data mode ──
    public static bool UseMockData { get; set; } = true;

    // ── Company branding ──
    public const string CompanyName     = "سیستم مدیریت اعضا";
    public const string CompanyTagline  = "سامانه یکپارچه مدیریت منابع انسانی";
    public const string AppVersion      = "3.0";
    public const string CopyrightYear   = "2026";

    // ── Template folder ──
    // Set this to the folder where you keep your .docx and .xlsx templates.
    // The app scans this folder and shows templates as checkboxes.
    // Default: "Templates" folder next to the .exe
    public static string TemplateFolderPath { get; set; } =
        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Templates");

    /// <summary>Ensures the template folder exists.</summary>
    public static void EnsureTemplateFolderExists()
    {
        if (!Directory.Exists(TemplateFolderPath))
            Directory.CreateDirectory(TemplateFolderPath);
    }

    /// <summary>Gets all .docx templates from the folder.</summary>
    public static string[] GetWordTemplates()
    {
        EnsureTemplateFolderExists();
        return Directory.GetFiles(TemplateFolderPath, "*.docx");
    }

    /// <summary>Gets all .xlsx templates from the folder.</summary>
    public static string[] GetExcelTemplates()
    {
        EnsureTemplateFolderExists();
        return Directory.GetFiles(TemplateFolderPath, "*.xlsx");
    }
}
