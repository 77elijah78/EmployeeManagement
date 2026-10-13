using System.Reflection;
using System.Runtime.InteropServices;

namespace EmployeeManagement.Services;

/// <summary>
/// Safely bridges legacy Word <c>.doc</c> files and the Open XML documents consumed by DocX.
/// A real binary <c>.doc</c> is never passed to DocX as if it were a <c>.docx</c>; when Microsoft
/// Word is installed it is converted in a temporary location, otherwise a clear actionable error
/// is shown. Files that merely have a <c>.doc</c> suffix but are actually Open XML packages are
/// also handled safely.
/// </summary>
public static class WordTemplateSupport
{
    private const int WdFormatDocument = 0;
    private const int WdFormatDocumentDefault = 16;

    public static bool IsWordTemplate(string? path)
    {
        string extension = Path.GetExtension(path ?? string.Empty);
        return string.Equals(extension, ".doc", StringComparison.OrdinalIgnoreCase)
            || string.Equals(extension, ".docx", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Creates an Open XML copy of a source Word template when necessary. Dispose the returned
    /// instance as soon as the caller has finished loading the document.
    /// </summary>
    public static WordTemplateSource OpenTemplate(string templatePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(templatePath);
        if (!File.Exists(templatePath))
            throw new FileNotFoundException("فایل قالب ورد انتخاب نشده یا در دسترس نیست.", templatePath);

        string fullPath = Path.GetFullPath(templatePath);
        string extension = Path.GetExtension(fullPath).ToLowerInvariant();
        if (extension == ".docx") return new WordTemplateSource(fullPath, deleteOnDispose: false);
        if (extension != ".doc")
            throw new InvalidOperationException("فایل قالب ورد باید با پسوند .doc یا .docx باشد.");

        string convertedPath = CreateTemporaryPath(".docx");
        try
        {
            if (IsOpenXmlPackage(fullPath))
            {
                // A few users rename a .docx file to .doc. Keep it usable without claiming that
                // a binary .doc can be read by DocX.
                File.Copy(fullPath, convertedPath, overwrite: true);
            }
            else
            {
                ConvertWithMicrosoftWord(fullPath, convertedPath, WdFormatDocumentDefault);
            }
            return new WordTemplateSource(convertedPath, deleteOnDispose: true);
        }
        catch
        {
            TryDelete(convertedPath);
            throw;
        }
    }

    /// <summary>
    /// Creates a write target for a DocX export. A requested <c>.doc</c> output is generated as
    /// temporary Open XML first, then converted by Microsoft Word on <see cref="WordTemplateOutput.Commit"/>.
    /// </summary>
    public static WordTemplateOutput CreateOutput(string outputPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        string fullPath = Path.GetFullPath(outputPath);
        string extension = Path.GetExtension(fullPath).ToLowerInvariant();
        return extension switch
        {
            ".docx" => new WordTemplateOutput(fullPath, fullPath, convertToLegacy: false),
            ".doc" => new WordTemplateOutput(fullPath, CreateTemporaryPath(".docx"), convertToLegacy: true),
            _ => throw new InvalidOperationException("خروجی ورد باید با پسوند .doc یا .docx ذخیره شود."),
        };
    }

    internal static void ConvertOpenXmlToLegacy(string sourcePath, string destinationPath)
        => ConvertWithMicrosoftWord(sourcePath, destinationPath, WdFormatDocument);

    private static bool IsOpenXmlPackage(string path)
    {
        using var stream = File.OpenRead(path);
        Span<byte> signature = stackalloc byte[4];
        return stream.Read(signature) == signature.Length
            && signature[0] == (byte)'P'
            && signature[1] == (byte)'K'
            && signature[2] == 3
            && signature[3] == 4;
    }

    private static string CreateTemporaryPath(string extension)
    {
        string directory = Path.Combine(Path.GetTempPath(), "EmployeeManagement", "WordConversion");
        Directory.CreateDirectory(directory);
        return Path.Combine(directory, Guid.NewGuid().ToString("N") + extension);
    }

    private static void ConvertWithMicrosoftWord(string sourcePath, string destinationPath, int format)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new InvalidOperationException(
                "برای تبدیل فایل قدیمی .doc باید Microsoft Word روی ویندوز نصب باشد. لطفاً فایل را به .docx تبدیل کنید و دوباره انتخاب کنید.");
        }

        Type? applicationType = Type.GetTypeFromProgID("Word.Application");
        if (applicationType is null)
        {
            throw new InvalidOperationException(
                "برای استفاده از فایل قدیمی .doc، Microsoft Word باید روی این رایانه نصب باشد. یا فایل را ابتدا به .docx تبدیل کنید.");
        }

        object? application = null;
        object? documents = null;
        object? document = null;
        try
        {
            application = Activator.CreateInstance(applicationType)
                ?? throw new InvalidOperationException("امکان اجرای Microsoft Word برای تبدیل فایل .doc وجود ندارد.");
            SetComProperty(applicationType, application, "Visible", false);
            SetComProperty(applicationType, application, "DisplayAlerts", 0);

            documents = applicationType.InvokeMember("Documents", BindingFlags.GetProperty, null, application, null);
            if (documents is null)
                throw new InvalidOperationException("امکان دسترسی به اسناد Microsoft Word وجود ندارد.");

            Type documentsType = documents.GetType();
            document = documentsType.InvokeMember(
                "Open",
                BindingFlags.InvokeMethod | BindingFlags.OptionalParamBinding,
                null,
                documents,
                new object?[] { sourcePath, Type.Missing, true });
            if (document is null)
                throw new InvalidOperationException("Microsoft Word نتوانست فایل قالب را باز کند.");

            SaveComDocument(document, destinationPath, format);
            if (!File.Exists(destinationPath) || new FileInfo(destinationPath).Length == 0)
                throw new InvalidOperationException("Microsoft Word فایل تبدیل‌شده را ایجاد نکرد.");
        }
        catch (InvalidOperationException)
        {
            throw;
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException(
                $"تبدیل فایل ورد انجام نشد. فایل .doc را در Word باز کرده و به .docx ذخیره کنید. جزئیات: {exception.Message}",
                exception);
        }
        finally
        {
            TryInvokeComMethod(document, "Close", false);
            TryInvokeComMethod(application, "Quit", false);
            ReleaseComObject(document);
            ReleaseComObject(documents);
            ReleaseComObject(application);
        }
    }

    private static void SaveComDocument(object document, string destinationPath, int format)
    {
        Type documentType = document.GetType();
        try
        {
            documentType.InvokeMember(
                "SaveAs2",
                BindingFlags.InvokeMethod | BindingFlags.OptionalParamBinding,
                null,
                document,
                new object?[] { destinationPath, format });
        }
        catch (MissingMethodException)
        {
            // Older supported Word versions expose SaveAs rather than SaveAs2.
            documentType.InvokeMember(
                "SaveAs",
                BindingFlags.InvokeMethod | BindingFlags.OptionalParamBinding,
                null,
                document,
                new object?[] { destinationPath, format });
        }
    }

    private static void SetComProperty(Type type, object instance, string name, object value)
    {
        try
        {
            type.InvokeMember(name, BindingFlags.SetProperty, null, instance, new[] { value });
        }
        catch
        {
            // The conversion still works if a specific Word version does not expose one of these
            // optional automation properties.
        }
    }

    private static void TryInvokeComMethod(object? instance, string name, params object?[] arguments)
    {
        if (instance is null) return;
        try
        {
            instance.GetType().InvokeMember(
                name,
                BindingFlags.InvokeMethod | BindingFlags.OptionalParamBinding,
                null,
                instance,
                arguments);
        }
        catch
        {
            // Best-effort shutdown only; the original conversion exception is more useful.
        }
    }

    private static void ReleaseComObject(object? instance)
    {
        if (instance is null || !Marshal.IsComObject(instance)) return;
        try { Marshal.FinalReleaseComObject(instance); }
        catch { }
    }

    internal static void TryDelete(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch { }
    }
}

/// <summary>Temporary Open XML source prepared by <see cref="WordTemplateSupport.OpenTemplate"/>.</summary>
public sealed class WordTemplateSource : IDisposable
{
    private readonly bool deleteOnDispose;

    internal WordTemplateSource(string openXmlPath, bool deleteOnDispose)
    {
        OpenXmlPath = openXmlPath;
        this.deleteOnDispose = deleteOnDispose;
    }

    public string OpenXmlPath { get; }

    public void Dispose()
    {
        if (deleteOnDispose) WordTemplateSupport.TryDelete(OpenXmlPath);
    }
}

/// <summary>Temporary Open XML output that can be finalized as .doc or .docx.</summary>
public sealed class WordTemplateOutput : IDisposable
{
    private readonly string requestedPath;
    private readonly bool convertToLegacy;
    private bool committed;

    internal WordTemplateOutput(string requestedPath, string openXmlPath, bool convertToLegacy)
    {
        this.requestedPath = requestedPath;
        OpenXmlPath = openXmlPath;
        this.convertToLegacy = convertToLegacy;
    }

    public string OpenXmlPath { get; }

    public void Commit()
    {
        if (committed) return;
        if (!File.Exists(OpenXmlPath))
            throw new InvalidOperationException("فایل خروجی ورد ایجاد نشد.");
        if (convertToLegacy)
            WordTemplateSupport.ConvertOpenXmlToLegacy(OpenXmlPath, requestedPath);
        committed = true;
    }

    public void Dispose()
    {
        if (convertToLegacy) WordTemplateSupport.TryDelete(OpenXmlPath);
    }
}
