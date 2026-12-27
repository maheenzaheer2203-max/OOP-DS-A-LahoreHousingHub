using System.Drawing.Drawing2D;

namespace HousingHub;

internal static class WorkspaceStyle
{
    public static readonly Color Ink = Color.FromArgb(25, 39, 53);
    public static readonly Color Muted = Color.FromArgb(91, 108, 123);
    public static readonly Color Forest = Color.FromArgb(16, 45, 38);
    public static readonly Color Accent = Color.FromArgb(8, 122, 91);
    public static readonly Color Canvas = Color.FromArgb(246, 244, 238);
    public static readonly Color Line = Color.FromArgb(216, 225, 231);
    public static readonly Color Mint = Color.FromArgb(223, 243, 241);
    public static readonly Color Header = Color.FromArgb(232, 239, 244);

    public static Button Button(string text, bool primary = false)
    {
        var button = new Button
        {
            Text = text, AutoSize = true, MinimumSize = new Size(0, 36),
            FlatStyle = FlatStyle.Flat, Padding = new Padding(11, 0, 11, 0),
            BackColor = primary ? Accent : Color.White,
            ForeColor = primary ? Color.White : Ink,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 8, 8)
        };
        button.FlatAppearance.BorderColor = primary ? Accent : Line;
        button.FlatAppearance.MouseOverBackColor = primary ? Forest : Mint;
        return button;
    }

    public static Label Label(string text, bool heading = false)
    {
        return new Label
        {
            Text = text, AutoSize = true, ForeColor = heading ? Ink : Muted,
            Font = new Font("Segoe UI", heading ? 23 : 10, heading ? FontStyle.Bold : FontStyle.Regular),
            Margin = new Padding(0, heading ? 0 : 3, 0, heading ? 4 : 10)
        };
    }

    public static void Round(Control control, int radius)
    {
        void UpdateShape()
        {
            if (control.Width < radius * 2 || control.Height < radius * 2) return;
            var bounds = control.ClientRectangle;
            int d = radius * 2;
            using var shape = new GraphicsPath();
            shape.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
            shape.AddArc(bounds.Right - d, bounds.Top, d, d, 270, 90);
            shape.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            shape.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90, 90);
            shape.CloseFigure();
            var previous = control.Region;
            control.Region = new Region(shape);
            previous?.Dispose();
        }
        control.SizeChanged += (_, _) => UpdateShape();
        UpdateShape();
    }
}

