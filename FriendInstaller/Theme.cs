using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace FlockSetup;

internal static class Theme
{
    internal static readonly Color Background = Color.FromArgb(246, 248, 251);
    internal static readonly Color Ink = Color.FromArgb(24, 34, 51);
    internal static readonly Color Muted = Color.FromArgb(102, 115, 135);
    internal static readonly Color Line = Color.FromArgb(225, 231, 239);
    internal static readonly Color Navy = Color.FromArgb(20, 31, 49);
    internal static readonly Color Blue = Color.FromArgb(44, 97, 223);
    internal static readonly Color Green = Color.FromArgb(25, 123, 89);
    internal static Font Font(float size = 10, bool bold = false) => new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular);
    internal static Label Label(Control parent, string text, int x, int y, int w, int h, float size = 10, bool bold = false, Color? color = null)
    {
        var label = new Label { Text = text, UseMnemonic = false, Bounds = new Rectangle(x, y, w, h), Font = Font(size, bold), ForeColor = color ?? Ink, BackColor = Color.Transparent };
        parent.Controls.Add(label); return label;
    }
    internal static LinkLabel Link(Control parent, string text, int x, int y, int w, EventHandler action)
    {
        var link = new LinkLabel { Text = text, UseMnemonic = false, BackColor = Color.Transparent, Bounds = new Rectangle(x, y, w, 25), LinkColor = Blue, ActiveLinkColor = Blue, VisitedLinkColor = Blue, LinkBehavior = LinkBehavior.HoverUnderline, Font = Font(9) };
        link.LinkClicked += (s, e) => action(s, e); parent.Controls.Add(link); return link;
    }
    internal static void Init(Form form, string title, Size size)
    {
        form.Text = title; form.ClientSize = size; form.BackColor = Background; form.Font = Font();
        form.AutoScaleDimensions = new SizeF(96, 96); form.AutoScaleMode = AutoScaleMode.Dpi;
        form.StartPosition = FormStartPosition.CenterParent; form.FormBorderStyle = FormBorderStyle.FixedSingle; form.MaximizeBox = false;
        form.Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
    }
    internal static string Resource(string name)
    {
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        using (var reader = new StreamReader(stream ?? throw new InvalidOperationException("Missing document: " + name))) return reader.ReadToEnd();
    }
    internal static GraphicsPath Rounded(RectangleF rect, float radius)
    {
        var path = new GraphicsPath(); float d = radius * 2;
        path.AddArc(rect.X, rect.Y, d, d, 180, 90); path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90); path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90); path.CloseFigure(); return path;
    }
}

internal sealed class Card : Panel
{
    internal Card() { DoubleBuffered = true; BackColor = Theme.Background; }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var shape = Theme.Rounded(new RectangleF(.5f, .5f, Width - 1, Height - 1), 10 * DeviceDpi / 96f))
        using (var brush = new SolidBrush(Color.White))
        using (var pen = new Pen(Theme.Line)) { e.Graphics.FillPath(brush, shape); e.Graphics.DrawPath(pen, shape); }
        base.OnPaint(e);
    }
}

internal sealed class ActionButton : Button
{
    internal bool Primary;
    private bool hover;
    internal ActionButton(bool primary = false)
    {
        Primary = primary; Font = Theme.Font(10, true); FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand; SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        MouseEnter += (s, e) => { hover = true; Invalidate(); }; MouseLeave += (s, e) => { hover = false; Invalidate(); };
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent.BackColor); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var fill = !Enabled ? Theme.Line : Primary ? (hover ? Color.FromArgb(32, 78, 188) : Theme.Blue) : hover ? Theme.Background : Color.White;
        using (var shape = Theme.Rounded(new RectangleF(.5f, .5f, Width - 1, Height - 1), 7 * DeviceDpi / 96f))
        using (var brush = new SolidBrush(fill))
        using (var pen = new Pen(Primary ? fill : Theme.Line)) { e.Graphics.FillPath(brush, shape); e.Graphics.DrawPath(pen, shape); }
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, !Enabled ? Theme.Muted : Primary ? Color.White : Theme.Ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -5, -5));
    }
}
