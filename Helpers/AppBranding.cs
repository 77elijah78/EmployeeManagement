using System.Drawing;
using System.Windows.Forms;

namespace EmployeeManagement.Helpers;

/// <summary>
/// The icon is compiled into the executable from Assets/app.ico. Read it back from the running
/// executable so the same artwork can be used in form chrome and the sidebar without a second,
/// possibly stale copy of the image beside the application.
/// </summary>
public static class AppBranding
{
    public static Icon LoadApplicationIcon()
    {
        try
        {
            return Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;
        }
        catch
        {
            return SystemIcons.Application;
        }
    }
}
