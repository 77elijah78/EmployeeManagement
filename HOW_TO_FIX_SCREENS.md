# How to Fix Each Screen — Same as Dashboard

The dashboard works perfectly with right-aligned Persian layout.
Apply the same pattern to every other screen.

## The 3-Step Pattern

### Step 1: Anchor panels to the right
Every panel/card that you create, add:
```csharp
var card = new DoubleBufferedPanel { 
    Size = new Size(700, 400), 
    Anchor = AnchorStyles.Top | AnchorStyles.Right,  // ← ADD THIS
    BackColor = Color.Transparent 
};
```

### Step 2: Right-align painted text
Every `g.DrawString()` in Paint events, change to `PaintHelper.DrawRight()`:
```csharp
// BEFORE (left-aligned):
g.DrawString("سلام", font, brush, 20, y);

// AFTER (right-aligned):
PaintHelper.DrawRight(g, "سلام", font, color, panelWidth, 20, y);
```

### Step 3: Position cards from right in Resize event
```csharp
Resize += (s, e) => 
{
    int W = ClientSize.Width;
    int R = 24; // right margin
    myCard.Location = new Point(W - myCard.Width - R, y);
};
```

---

## Screen-by-Screen Guide

### EmployeesView.cs
The toolbar and grid are fine (grid already has RTL).
- The toolbar buttons are already anchored right ✓
- Grid fills the content area ✓
- Card view: change card Paint to use `PaintHelper.DrawRight()` ✓ (already done)

### CreateOrderView.cs
1. Add `Anchor = AnchorStyles.Top | AnchorStyles.Right` to the form card
2. Add a `Resize` handler to position the card from the right:
```csharp
Resize += (s, e) => card.Location = new Point(ClientSize.Width - card.Width - 24, 16);
```
3. The sidebar templates are already positioned with fixed `sx = 770`

### OrdersHistoryView.cs
1. Add anchor to tabBar, datePanel, filterPanel, gridPanel
2. Add Resize to position them from right

### TimeTrackingView.cs
1. Add anchor to filterBar, summaryBar, gridBox
2. Add Resize to position from right

### DepartmentsView.cs
1. Add anchor to formCard, gridBox
2. Add Resize to position from right

### SettingsView.cs
1. Add anchor to each card section
2. Add Resize to position from right

### BackupView.cs
1. Add anchor to card, lstBackups
2. Add Resize to position from right

### ImportEmployeesView.cs
1. Add anchor to all panels
2. Add Resize to position from right

---

## Quick Fix Template

For any screen, add this at the end of BuildUI():

```csharp
// Collect all direct child controls that need right-positioning
Resize += (s, e) =>
{
    int W = ClientSize.Width;
    int R = 24;
    foreach (Control c in Controls)
    {
        if (c.Dock == DockStyle.None && c is not FlowLayoutPanel)
        {
            c.Location = new Point(W - c.Width - R, c.Location.Y);
        }
    }
};
// Trigger initial layout
Load += (s, e) => OnResize(EventArgs.Empty);
```

This moves ALL non-docked controls to the right edge automatically.
Add this to: CreateOrderView, OrdersHistoryView, TimeTrackingView, 
DepartmentsView, SettingsView, BackupView, ImportEmployeesView.
