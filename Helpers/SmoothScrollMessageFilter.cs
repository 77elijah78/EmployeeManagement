namespace EmployeeManagement.Helpers;

/// <summary>
/// Tames the mouse wheel for page-level scroll containers. WinForms' default wheel
/// handling scrolls an AutoScroll page in large jumps (and a scrollbar appearing or
/// hiding mid-scroll re-anchors the content, which reads as the page "jumping").
/// This filter scrolls scrollable pages in small, fixed steps instead. Controls that
/// own the wheel themselves — grids, list boxes and text editors — keep their native
/// behaviour untouched.
/// </summary>
public sealed class SmoothScrollMessageFilter : IMessageFilter
{
    private const int WM_MOUSEWHEEL = 0x020A;
    private const int StepPerNotch = 56; // px per wheel notch: about two text rows

    public bool PreFilterMessage(ref Message m)
    {
        if (m.Msg != WM_MOUSEWHEEL) return false;

        Control? control = Control.FromChildHandle(m.HWnd);
        if (control is null) return false;

        // Native wheel owners keep their own scrolling/selection behaviour.
        if (control is DataGridView or ListBox or TextBoxBase) return false;
        for (Control? c = control; c is not null; c = c.Parent)
            if (c is DataGridView or ListBox) return false;

        // Find the nearest scrollable page around the control under the cursor.
        ScrollableControl? page = null;
        for (Control? c = control; c is not null; c = c.Parent)
        {
            if (c is ScrollableControl candidate && candidate.AutoScroll)
            {
                page = candidate;
                break;
            }
        }
        if (page is null) return false;

        int delta = (short)((m.WParam.ToInt64() >> 16) & 0xFFFF);
        if (delta == 0) return false;

        int notches = Math.Max(1, Math.Abs(delta) / 120);
        int step = StepPerNotch * notches * (delta < 0 ? 1 : -1); // wheel down = scroll down

        try
        {
            var display = page.DisplayRectangle;
            int currentOffset = -page.AutoScrollPosition.Y;
            int maxOffset = Math.Max(0, display.Height - page.ClientSize.Height);
            int newOffset = Math.Clamp(currentOffset + step, 0, maxOffset);
            if (newOffset == currentOffset) return false;
            page.AutoScrollPosition = new Point(-page.AutoScrollPosition.X, newOffset);
            return true; // consumed: the default (jumpy) handling must not also run
        }
        catch
        {
            return false;
        }
    }
}
