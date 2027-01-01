using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace FlockSetup;

internal enum InfoPage { Overview, Credits, Licenses, Tests, Updates }

internal sealed class InfoForm : Form
{
    private readonly Panel content = new Panel();
    private readonly Button[] navigation = new Button[5];
    private readonly string[] titles = { "Overview", "Credits", "Licenses & documents", "Test status", "Updates" };

    internal InfoForm(InfoPage initial)
    {
        Theme.Init(this, "About Cult Together", new Size(850, 630));
        var rail = new Panel { Bounds = new Rectangle(0, 0, 200, 630), BackColor = Theme.Navy }; Controls.Add(rail);
        Theme.Label(rail, "Cult\r\nTogether", 24, 31, 160, 90, 22, true, Color.White);
        for (int i = 0; i < navigation.Length; i++)
        {
            var page = (InfoPage)i;
            var button = new Button { Text = titles[i], UseMnemonic = false, Bounds = new Rectangle(12, 150 + 50 * i, 176, 42), FlatStyle = FlatStyle.Flat, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(10, 0, 0, 0), Font = Theme.Font(10), ForeColor = Color.White, BackColor = Theme.Navy, Cursor = Cursors.Hand };
            button.FlatAppearance.BorderSize = 0; button.Click += (s, e) => Select(page); navigation[i] = button; rail.Controls.Add(button);
        }
        Theme.Label(rail, "SETUP 0.2.0\r\nMOD BUNDLE 0.1.2", 24, 544, 170, 52, 9, true, Color.FromArgb(151, 170, 197));
        content.Bounds = new Rectangle(224, 25, 602, 590); content.AutoScroll = true; Controls.Add(content);
        Select(initial);
    }
    private void Select(InfoPage page)
    {
        while (content.Controls.Count > 0) content.Controls[0].Dispose(); content.AutoScrollPosition = Point.Empty;
        for (int i = 0; i < navigation.Length; i++) { navigation[i].BackColor = i == (int)page ? Color.FromArgb(43, 61, 87) : Theme.Navy; navigation[i].Font = Theme.Font(10, i == (int)page); }
        Theme.Label(content, titles[(int)page], 8, 2, 570, 48, 24, true);
        switch (page)
        {
            case InfoPage.Overview: Overview(); break;
            case InfoPage.Credits: Credits(); break;
            case InfoPage.Licenses: Documents(); break;
            case InfoPage.Tests: Tests(); break;
            case InfoPage.Updates: UpdatePage(); break;
        }
    }
    private void Overview()
    {
        Theme.Label(content, "Cult Together · Community co-op for Cult of the Lamb.", 10, 61, 570, 32, 11, false, Theme.Muted);
        Block("One setup on both PCs", "Find the Steam installation, install the bundle, then launch through Steam. Online players should use matching game and mod versions.", 113, 106);
        Block("Your installation", "Built for the Windows x64 Steam game, version 1.5.26.1060. The installer checks the game build and mod files before making changes.", 233, 106);
        Block("Backups are kept locally", "Saves and replaced files are copied before installation. After setup, use Open backup to find them. Installation details remain available in the main window.", 353, 106);
        Theme.Label(content, "Independent community package. Not affiliated with or endorsed by the game developers. The game and DLC are purchased separately.", 12, 484, 560, 66, 9, false, Theme.Muted);
    }
    private void Credits()
    {
        Theme.Label(content, "The projects that make this setup possible.", 10, 61, 570, 28, 11, false, Theme.Muted);
        Credit("BepInEx", "BepInEx contributors / Bepis", "5.4.23.5 x64 · Mod loader", "Project & source", "https://github.com/BepInEx/BepInEx", 104);
        Credit("COTL API", "xhayper and contributors", "0.3.4 · Shared mod framework", "Project & source", "https://github.com/xhayper/COTL_API", 214);
        Credit("Flock", "circuitwrenchy", "0.1.33 · Original online co-op mod", "Original mod page", "https://www.nexusmods.com/cultofthelamb/mods/127", 324);
        var card = new Card { Bounds = new Rectangle(8, 434, 574, 100) }; content.Controls.Add(card);
        Theme.Label(card, "Shared Crusades & this installer", 16, 10, 540, 27, 11, true);
        Theme.Label(card, "Local companion build · 0.1.2", 16, 39, 540, 23, 10);
        Theme.Label(card, "Shared-crusade prototype and solo / couch co-op portal fixes.", 16, 67, 540, 23, 9, false, Theme.Muted);
        Theme.Label(content, "Original projects retain their authorship and applicable terms.", 12, 550, 565, 25, 9, false, Theme.Muted);
    }
    private void Credit(string name, string author, string role, string linkText, string url, int y)
    {
        var card = new Card { Bounds = new Rectangle(8, y, 574, 98) }; content.Controls.Add(card);
        Theme.Label(card, name, 16, 10, 340, 27, 12, true);
        Theme.Label(card, author, 16, 40, 540, 23, 10);
        Theme.Label(card, role, 16, 68, 360, 23, 9, false, Theme.Muted);
        Theme.Link(card, linkText, 414, 15, 150, (s, e) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }));
    }
    private void Documents()
    {
        Theme.Label(content, "Choose a document to read its original text.", 10, 61, 570, 28, 11, false, Theme.Muted);
        var select = new ComboBox { Bounds = new Rectangle(10, 104, 568, 30), DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.Font(10) };
        select.Items.AddRange(new object[] { "BepInEx — MIT license", "COTL API — original README", "Flock — original installation guide" }); content.Controls.Add(select);
        var text = new TextBox { Bounds = new Rectangle(10, 160, 568, 365), Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = Color.White, Font = Theme.Font(10), BorderStyle = BorderStyle.FixedSingle };
        content.Controls.Add(text);
        string[] resources = { "FlockSetup.Licenses.BepInEx.txt", "FlockSetup.Docs.CotlApi.txt", "FlockSetup.Docs.Flock.txt" };
        select.SelectedIndexChanged += (s, e) => { text.Text = Theme.Resource(resources[select.SelectedIndex]).Replace("\r\n", "\n").Replace("\n", Environment.NewLine); text.SelectionStart = 0; text.SelectionLength = 0; text.ScrollToCaret(); };
        select.SelectedIndex = 0;
        Theme.Label(content, "The README and installation guide are reference documents. This setup automates the installation steps; they are not additional license grants.", 12, 540, 565, 47, 9, false, Theme.Muted);
    }
    private void Tests()
    {
        Theme.Label(content, "Verified behavior and remaining limits.", 10, 61, 570, 28, 11, false, Theme.Muted);
        TestRow("Installer, backups & updates", "74 automated checks passed, including rollback.", "PASSED", true, 112);
        TestRow("Mod startup", "All included plugins load on the host PC.", "VERIFIED", true, 194);
        TestRow("Solo return to cult", "Live portal return confirmed on the host PC.", "VERIFIED", true, 276);
        TestRow("Local couch co-op return", "Two-player portal return confirmed by the player.", "VERIFIED", true, 358);
        TestRow("Two-PC shared crusades", "Full online gameplay still needs a live test.", "UNVERIFIED", false, 440);
        Theme.Label(content, "Prototype limits: guest relic activation is blocked. Special bosses, DLC encounters and complex combat effects need further validation.", 12, 535, 565, 50, 9, false, Theme.Muted);
    }
    private void UpdatePage()
    {
        Theme.Label(content, "New versions are published through GitHub Releases.", 10, 61, 570, 32, 11, false, Theme.Muted);
        Block("Your version", "Cult Together setup " + Updates.DisplayVersion + "\r\nMod bundle 0.1.2 · Shared Crusades 0.1.2", 112, 109);
        var card = new Card { Bounds = new Rectangle(8, 239, 574, 170) }; content.Controls.Add(card);
        var status = Theme.Label(card, "Check for a newer version", 16, 15, 540, 30, 12, true);
        var detail = Theme.Label(card, "Setup also checks when you open it with an internet connection.", 16, 53, 540, 48, 10, false, Theme.Muted);
        var check = new ActionButton(true) { Text = "Check for updates", Bounds = new Rectangle(16, 113, 185, 38) }; card.Controls.Add(check);
        var download = Theme.Link(card, "View new release", 223, 122, 190, (s, e) => { }); download.Visible = false;
        string releaseUrl = null;
        download.LinkClicked += (s, e) => { if (releaseUrl != null) Process.Start(new ProcessStartInfo(releaseUrl) { UseShellExecute = true }); };
        check.Click += async (s, e) =>
        {
            check.Enabled = false; download.Visible = false; status.Text = "Checking GitHub…"; detail.Text = "Looking for the latest published Windows installer.";
            var result = await global::FlockSetup.Updates.Check();
            if (check.IsDisposed || status.IsDisposed) return;
            status.Text = result.Message; detail.Text = result.Detail; releaseUrl = result.ReleaseUrl; download.Visible = result.Available; check.Enabled = true;
        };
        Theme.Link(content, "Open releases on GitHub", 12, 433, 270, (s, e) => Process.Start(new ProcessStartInfo(global::FlockSetup.Updates.Releases) { UseShellExecute = true }));
        Theme.Link(content, "Project source & issue tracker", 12, 471, 330, (s, e) => Process.Start(new ProcessStartInfo(global::FlockSetup.Updates.Repository) { UseShellExecute = true }));
        Theme.Label(content, "Update checks send a normal request to GitHub. Downloads open in your browser. Run the new installer with the game closed to apply an update.", 12, 526, 565, 58, 9, false, Theme.Muted);
    }
    private void TestRow(string title, string description, string state, bool passed, int y)
    {
        var card = new Card { Bounds = new Rectangle(8, y, 574, 70) }; content.Controls.Add(card);
        Theme.Label(card, title, 16, 9, 400, 25, 11, true);
        Theme.Label(card, state, 449, 13, 118, 24, 8, true, passed ? Theme.Green : Theme.Muted);
        Theme.Label(card, description, 16, 39, 542, 23, 9, false, Theme.Muted);
    }
    private void Block(string title, string text, int y, int height)
    {
        var card = new Card { Bounds = new Rectangle(8, y, 574, height) }; content.Controls.Add(card);
        Theme.Label(card, title, 16, 12, 540, 28, 12, true);
        Theme.Label(card, text, 16, 46, 540, height - 49, 10, false, Theme.Muted);
    }
}
