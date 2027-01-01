using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
namespace FlockSetup;
internal static class Theme
{
    internal static readonly Color Background = Color.White;
    internal static readonly Color Ink = Color.FromArgb(35, 35, 35);
    internal static readonly Color Muted = Color.FromArgb(100, 100, 100);
    internal static Font Font(float size = 10, bool bold = false) => new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular);
    internal static Label Label(Control parent, string text, int x, int y, int w, int h, float size = 10, bool bold = false, Color? color = null)
    { var label = new Label { Text = text, UseMnemonic = false, Bounds = new Rectangle(x, y, w, h), Font = Font(size, bold), ForeColor = color ?? Ink, BackColor = Color.Transparent }; parent.Controls.Add(label); return label; }
    internal static LinkLabel Link(Control parent, string text, int x, int y, int w, EventHandler action)
    { var link = new LinkLabel { Text = text, UseMnemonic = false, BackColor = Color.Transparent, Bounds = new Rectangle(x, y, w, 25), LinkColor = Color.FromArgb(0, 87, 174), LinkBehavior = LinkBehavior.HoverUnderline, Font = Font(9) }; link.LinkClicked += (s, e) => action(s, e); parent.Controls.Add(link); return link; }
    internal static void Init(Form form, string title, Size size)
    { form.Text = title; form.ClientSize = size; form.BackColor = Background; form.Font = Font(); form.AutoScaleDimensions = new SizeF(96, 96); form.AutoScaleMode = AutoScaleMode.Dpi; form.StartPosition = FormStartPosition.CenterParent; form.FormBorderStyle = FormBorderStyle.FixedSingle; form.MaximizeBox = false; form.Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); }
    internal static string Resource(string name)
    { using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)) using (var reader = new StreamReader(stream ?? throw new InvalidOperationException("Missing document: " + name))) return reader.ReadToEnd(); }
}
