using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FlockSetup;

internal sealed class SetupForm : Form
{
    private readonly ComboBox folder = new ComboBox();
    private readonly ActionButton browse = new ActionButton();
    private readonly ActionButton install = new ActionButton(true);
    private readonly Label status;
    private readonly Label hint;
    private readonly Label found;
    private readonly LinkLabel backup;
    private readonly TextBox log = new TextBox();
    private readonly ProgressBar progress = new ProgressBar();
    private readonly bool preview;
    private bool busy;
    private InstallResult result;

    internal SetupForm(bool preview = false)
    {
        this.preview = preview;
        Theme.Init(this, "Cult Together" + (preview ? " — Preview" : ""), new Size(860, 690));
        StartPosition = FormStartPosition.CenterScreen;
        var rail = new Panel { Bounds = new Rectangle(0, 0, 216, 690), BackColor = Theme.Navy }; Controls.Add(rail);
        rail.Controls.Add(new PictureBox { Image = Icon.ToBitmap(), Bounds = new Rectangle(24, 44, 38, 38), SizeMode = PictureBoxSizeMode.Zoom });
        Theme.Label(rail, "Cult", 74, 26, 130, 40, 23, true, Color.White);
        Theme.Label(rail, "Together", 74, 62, 138, 40, 20, true, Color.White);
        Theme.Label(rail, "CO-OP FOR CULT OF THE LAMB", 24, 117, 185, 25, 7.5f, true, Color.FromArgb(151, 170, 197));
        Step(rail, "01", "Find your game", "Steam libraries are scanned", 170);
        Step(rail, "02", "Install the bundle", "Mods and startup correction", 264);
        Step(rail, "03", "Play through Steam", "Same setup on both PCs", 358);
        Theme.Label(rail, "Windows 64-bit\r\nAll files included", 24, 560, 165, 50, 9, false, Color.FromArgb(151, 170, 197));
        var about = Theme.Link(rail, "About this package", 24, 638, 170, (s, e) => ShowInfo(InfoPage.Overview));
        about.LinkColor = Color.FromArgb(185, 207, 255);
        var updates = Theme.Link(rail, "Updates", 24, 610, 170, (s, e) => ShowInfo(InfoPage.Updates));
        updates.LinkColor = about.LinkColor;
        Theme.Label(this, "Set up co-op", 248, 30, 460, 48, 25, true);
        Theme.Label(this, "Cult of the Lamb  /  Steam edition", 250, 85, 500, 26, 11, false, Theme.Muted);
        Theme.Label(this, "BUNDLE 0.1.2", 724, 45, 110, 25, 9, true, Theme.Blue);

        var game = new Card { Bounds = new Rectangle(248, 128, 580, 124) }; Controls.Add(game);
        Theme.Label(game, "Game folder", 20, 17, 290, 25, 11, true);
        found = Theme.Label(game, "SCANNING", 426, 20, 135, 22, 8, true, Theme.Muted);
        folder.SetBounds(20, 52, 414, 30); folder.DropDownStyle = ComboBoxStyle.DropDown; folder.Font = Theme.Font(9); game.Controls.Add(folder);
        folder.TextChanged += (s, e) => { if (!busy && result != null) { result = null; install.Text = "Install bundle"; backup.Visible = false; status.Text = "Ready to check and install"; hint.Text = "Close the game before continuing."; } };
        browse.Text = "Browse…"; browse.SetBounds(448, 48, 110, 36); browse.Click += Browse; game.Controls.Add(browse);
        Theme.Label(game, "Choose the folder containing Cult Of The Lamb.exe", 20, 91, 540, 22, 9, false, Theme.Muted);

        var mods = new Card { Bounds = new Rectangle(248, 270, 580, 204) }; Controls.Add(mods);
        Theme.Label(mods, "Included in your setup", 20, 15, 520, 28, 11, true);
        ModRow(mods, "BepInEx", "Mod loader · Windows x64", "5.4.23.5", 50);
        ModRow(mods, "COTL API", "Shared mod framework", "0.3.4", 87);
        ModRow(mods, "Flock", "Community online co-op mod", "0.1.33", 124);
        ModRow(mods, "Shared Crusades", "Experimental companion · portal fixes", "0.1.2", 161);
        var saves = new Card { Bounds = new Rectangle(248, 492, 580, 65) }; Controls.Add(saves);
        Theme.Label(saves, "✓", 18, 16, 32, 34, 20, true, Theme.Green);
        Theme.Label(saves, "Automatic backups", 58, 10, 490, 24, 10, true);
        Theme.Label(saves, "Saves and replaced files are copied before installation.", 58, 35, 495, 23, 9, false, Theme.Muted);
        Theme.Label(this, "Shared Crusades is experimental.", 250, 574, 350, 24, 9, false, Theme.Muted);
        Theme.Link(this, "View test status", 694, 574, 138, (s, e) => ShowInfo(InfoPage.Tests));

        var footer = new Panel { Bounds = new Rectangle(216, 610, 644, 80), BackColor = Color.White }; Controls.Add(footer);
        status = Theme.Label(footer, "Finding your game…", 32, 9, 380, 25, 11, true);
        hint = Theme.Label(footer, "Scanning your Steam libraries.", 32, 35, 380, 22, 9, false, Theme.Muted);
        Theme.Link(footer, "Install details", 32, 57, 120, (s, e) => ShowDetails());
        backup = Theme.Link(footer, "Open backup", 165, 57, 130, (s, e) => { if (result != null) Process.Start(new ProcessStartInfo("explorer.exe", "\"" + result.BackupFolder + "\"") { UseShellExecute = true }); }); backup.Visible = false;
        install.Text = "Install bundle"; install.SetBounds(432, 18, 180, 42); install.Enabled = false; install.Click += Install; footer.Controls.Add(install);
        progress.SetBounds(248, 601, 580, 4); progress.Style = ProgressBarStyle.Marquee; progress.Visible = false; Controls.Add(progress);
        log.Text = "Setup 0.2.0 · Mod bundle 0.1.2\r\nBackups are stored in %LOCALAPPDATA%\\FlockCoopSetup\\Backups.\r\n";
        Shown += Scan;
        Shown += async (s, e) => { if (!preview) { var update = await Updates.Check(); if (!IsDisposed && !Disposing && update.Available) updates.Text = "Update available"; } };
        FormClosing += (s, e) => { if (busy) { e.Cancel = true; status.Text = "Finishing installation…"; } };
        AcceptButton = install;
    }
    private static void Step(Control rail, string number, string title, string caption, int y)
    {
        Theme.Label(rail, number, 24, y, 40, 28, 15, true, Color.FromArgb(116, 158, 255));
        Theme.Label(rail, title, 24, y + 34, 180, 25, 11, true, Color.White);
        Theme.Label(rail, caption, 24, y + 62, 180, 25, 8, false, Color.FromArgb(151, 170, 197));
    }
    private static void ModRow(Control parent, string title, string caption, string version, int y)
    {
        Theme.Label(parent, title, 20, y, 177, 28, 10, true);
        Theme.Label(parent, caption, 199, y + 2, 270, 27, 9, false, Theme.Muted);
        Theme.Label(parent, version, 490, y + 2, 72, 27, 9, false, Theme.Muted);
    }
    private void ShowInfo(InfoPage page) { using (var info = new InfoForm(page)) info.ShowDialog(this); }
    private void ShowDetails()
    {
        using (var dialog = new Form())
        {
            Theme.Init(dialog, "Installation details", new Size(700, 400));
            dialog.Controls.Add(new TextBox { Text = log.Text, Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical, BackColor = Color.White, Font = Theme.Font(10) });
            dialog.ShowDialog(this);
        }
    }
    private async void Scan(object sender, EventArgs args)
    {
        try
        {
            var paths = await Task.Run(() => SteamFinder.Find());
            foreach (string path in paths) folder.Items.Add(path);
            if (paths.Count > 0) folder.SelectedIndex = 0;
            found.Text = paths.Count > 0 ? "STEAM GAME FOUND" : "SELECT A FOLDER"; found.ForeColor = paths.Count > 0 ? Theme.Green : Theme.Muted;
            status.Text = paths.Count > 0 ? "Ready to install" : "Choose your game folder";
            hint.Text = paths.Count > 1 ? "Choose the installation you play." : paths.Count == 0 ? "Use Browse to find your installation." : "Close the game before continuing.";
        }
        catch (Exception error) { status.Text = "Choose your game folder"; hint.Text = "Use Browse to find your installation."; Append(error.Message); }
        install.Enabled = true;
    }
    private void Browse(object sender, EventArgs args)
    {
        using (var dialog = new FolderBrowserDialog { Description = "Select the folder containing Cult Of The Lamb.exe", ShowNewFolderButton = false })
        {
            if (Directory.Exists(folder.Text)) dialog.SelectedPath = folder.Text;
            if (dialog.ShowDialog(this) == DialogResult.OK) { folder.Text = dialog.SelectedPath; status.Text = "Ready to check and install"; hint.Text = "Close the game before continuing."; }
        }
    }
    private async void Install(object sender, EventArgs args)
    {
        if (preview) { status.Text = "Preview mode"; hint.Text = "No files have been changed."; return; }
        if (result != null) { Process.Start(new ProcessStartInfo("steam://rungameid/1313140") { UseShellExecute = true }); return; }
        if (string.IsNullOrWhiteSpace(folder.Text)) { status.Text = "Choose your game folder first"; return; }
        string selected = folder.Text; busy = true; install.Enabled = browse.Enabled = folder.Enabled = false; progress.Visible = true; status.ForeColor = Theme.Ink;
        status.Text = "Installing your setup…"; hint.Text = "Checking files and creating backups.";
        try
        {
            result = await Task.Run(() => Installer.Install(selected, message => BeginInvoke(new Action(() => { Append(message); }))));
            status.Text = "You're ready to play"; status.ForeColor = Theme.Green; hint.Text = "Launch through Steam to get started.";
            Append("Save files backed up: " + result.SaveFilesBackedUp); Append("Backup: " + result.BackupFolder);
            backup.Visible = true; install.Text = "Launch via Steam";
        }
        catch (Exception error)
        {
            status.Text = "Installation stopped"; status.ForeColor = Color.FromArgb(172, 50, 50);
            hint.Text = "Open install details for the reason."; Append(error.ToString());
            MessageBox.Show(this, error.Message, "Installation stopped", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        finally { busy = false; install.Enabled = browse.Enabled = folder.Enabled = true; progress.Visible = false; }
    }
    private void Append(string message) { log.AppendText(message + "\r\n"); }
}
