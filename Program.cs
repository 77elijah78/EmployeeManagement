using EmployeeManagement.Forms;
using EmployeeManagement.Helpers;

namespace EmployeeManagement;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        ThemeManager.Initialize();
        // Small, even wheel steps on scrollable pages instead of the default jumps.
        Application.AddMessageFilter(new SmoothScrollMessageFilter());

        // Set entire app to RTL

        Application.Run(new LoginForm());
    }
}
