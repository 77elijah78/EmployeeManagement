using System.Runtime.CompilerServices;

namespace EmployeeManagement.Helpers;

/// <summary>
/// Fits a dialog to the available working area without clipping its authored content.
/// The original controls are moved, unchanged, into a fixed design canvas. A viewport owns
/// the scrolling, so the top and bottom of the canvas (and the action row) remain reachable
/// even when the window is smaller than the design.
/// </summary>
public static class ResponsiveDialog
{
    private static readonly ConditionalWeakTable<Control, Control> Canvases = new();

    /// <summary>Returns the scroll canvas when <paramref name="host"/> is a fitted dialog.</summary>
    internal static Control GetLayoutHost(Control host)
    {
        if (Canvases.TryGetValue(host, out Control? canvas) && canvas is not null && !canvas.IsDisposed)
            return canvas;
        return host;
    }

    public static void Fit(Form dialog, int designWidth, int designHeight)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        if (designWidth <= 0) throw new ArgumentOutOfRangeException(nameof(designWidth));
        if (designHeight <= 0) throw new ArgumentOutOfRangeException(nameof(designHeight));

        // Clear fixed-form constraints before measuring the new border metrics.
        dialog.MaximumSize = Size.Empty;
        dialog.MinimumSize = Size.Empty;
        dialog.AutoScroll = false;
        dialog.AutoScrollMinSize = Size.Empty;
        bool originalMaximizeBox = dialog.MaximizeBox;
        dialog.FormBorderStyle = FormBorderStyle.Sizable;
        dialog.MaximizeBox = originalMaximizeBox;

        FormStartPosition originalStartPosition = dialog.StartPosition;
        Rectangle working = Screen.FromControl(dialog).WorkingArea;
        if (working.Width <= 0 || working.Height <= 0)
            working = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1024, 768);

        int borderX = Math.Max(0, dialog.Width - dialog.ClientSize.Width);
        int borderY = Math.Max(0, dialog.Height - dialog.ClientSize.Height);
        int availableWidth = Math.Max(1, working.Width - borderX - 8);
        int availableHeight = Math.Max(1, working.Height - borderY - 8);
        int width = Math.Min(Math.Max(240, designWidth), availableWidth);
        int height = Math.Min(Math.Max(180, designHeight), availableHeight);

        var viewport = new Panel
        {
            Name = "ResponsiveDialogViewport",
            AutoScroll = true,
            AutoScrollMinSize = new Size(designWidth, designHeight),
            RightToLeft = RightToLeft.No, // keep scroll coordinates independent of RTL text
            BackColor = ThemeManager.BackDark,
            Dock = DockStyle.Fill,
        };
        var canvas = new DoubleBufferedPanel
        {
            Name = "ResponsiveDialogCanvas",
            Size = new Size(designWidth, designHeight),
            Location = Point.Empty,
            RightToLeft = RightToLeft.Yes,
            BackColor = ThemeManager.BackDark,
            Anchor = AnchorStyles.None,
        };

        dialog.SuspendLayout();
        viewport.SuspendLayout();
        canvas.SuspendLayout();
        try
        {
            // Moving the controls, rather than recreating the form, preserves every event
            // subscription, validation attachment, and dialog result property.
            List<Control> originalControls = dialog.Controls.Cast<Control>().ToList();
            dialog.Controls.Clear();
            foreach (Control control in originalControls)
                if (!control.IsDisposed) canvas.Controls.Add(control);
            dialog.Controls.Add(viewport);
            viewport.Controls.Add(canvas);
            Canvases.Remove(dialog);
            Canvases.Add(dialog, canvas);
            FormKit.MoveLayoutState(dialog, canvas);
        }
        finally
        {
            canvas.ResumeLayout(false);
            viewport.ResumeLayout(false);
            dialog.ResumeLayout(false);
        }

        dialog.ClientSize = new Size(width, height);
        dialog.StartPosition = originalStartPosition == FormStartPosition.CenterScreen
            ? FormStartPosition.CenterScreen
            : FormStartPosition.CenterParent;

        dialog.Shown += (sender, args) =>
        {
            if (dialog.IsDisposed || viewport.IsDisposed || !dialog.IsHandleCreated) return;
            dialog.BeginInvoke(new Action(() =>
            {
                if (dialog.IsDisposed || viewport.IsDisposed) return;
                int maxX = Math.Max(0, designWidth - viewport.ClientSize.Width);
                if (maxX > 0)
                    viewport.AutoScrollPosition = new Point(maxX, -viewport.AutoScrollPosition.Y);
            }));
        };
    }
}
