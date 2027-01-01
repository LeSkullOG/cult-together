using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FlockSetup;
internal sealed class SetupRow
{
    public string Name { get; set; }
    public string Version { get; set; }
    public string Status { get; set; }
}
internal sealed class ModernSetup
{
    private readonly Window window;
    private readonly bool preview;
    private readonly TextBox folder, notes;
    private readonly TextBlock status;
    private readonly ProgressBar progress;
    private readonly DataGrid components;
    private bool busy, ready;
    private string details = "", backupFolder;
    private UpdateResult update;
    private CancellationTokenSource cancellation;
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    private T Get<T>(string name) where T : class => (T)window.FindName(name);
    private Button Button(string name) => Get<Button>(name);
    internal ModernSetup(bool preview, string initialFolder)
    {
        this.preview = preview;
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("CultTogether.Shell.xaml")) window = (Window)XamlReader.Load(stream);
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("CultTogether.Icon")) window.Icon = BitmapFrame.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        if (preview) window.Title += " — Preview";
        window.SourceInitialized += (s, e) => { try { int dark = 1; DwmSetWindowAttribute(new WindowInteropHelper(window).Handle, 20, ref dark, 4); } catch (DllNotFoundException) { } };
        folder = Get<TextBox>("Folder"); notes = Get<TextBox>("Notes"); status = Get<TextBlock>("Status"); progress = Get<ProgressBar>("Progress"); components = Get<DataGrid>("Components");
        Get<TextBlock>("VersionLabel").Text = "Version " + Updates.DisplayVersion;
        Button("NavSetup").Click += (s, e) => Navigate(0);
        Button("NavUpdates").Click += (s, e) => Navigate(1);
        Button("NavAbout").Click += (s, e) => Navigate(2);
        Navigate(0);
        components.ItemsSource = new[] { new SetupRow { Name="BepInEx", Version="5.4.23.5 x64", Status="Not checked" }, new SetupRow { Name="COTL API", Version="0.3.4", Status="Not checked" }, new SetupRow { Name="Flock", Version="0.1.33", Status="Not checked" }, new SetupRow { Name="Shared Crusades", Version="0.1.2", Status="Not checked" } };
        folder.TextChanged += (s, e) => { ready = false; Button("Install").Content = "Install bundle"; Get<TextBlock>("HeroStatus").Text = "Check this installation before playing"; Get<System.Windows.Shapes.Ellipse>("ReadyDot").Fill = new SolidColorBrush(Color.FromRgb(166,160,172)); };
        Button("Browse").Click += (s, e) => { using (var dialog = new System.Windows.Forms.FolderBrowserDialog { Description="Select the folder containing Cult Of The Lamb.exe", ShowNewFolderButton=false }) { if (Directory.Exists(folder.Text)) dialog.SelectedPath=folder.Text; if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK) folder.Text=dialog.SelectedPath; } };
        Button("Check").Click += async (s, e) => await Inspect();
        Button("Install").Click += async (s, e) => { if (ready) { if (!preview) Open("steam://rungameid/1313140"); else status.Text="Preview: game launch disabled."; } else await Install(false); };
        Button("Repair").Click += async (s, e) => await Install(true);
        Button("Remove").Click += async (s, e) => await Remove();
        Button("Backups").Click += (s, e) => { var path=backupFolder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FlockCoopSetup","Backups"); if(Directory.Exists(path)) Open(path); else MessageBox.Show(window,"No backups have been created yet.","Backups"); };
        Button("UpdateCheck").Click += async (s, e) => await CheckUpdates();
        Button("Download").Click += async (s, e) => await Download();
        Button("Cancel").Click += (s, e) => cancellation?.Cancel();
        Button("Release").Click += (s, e) => Open(update?.ReleaseUrl ?? Updates.Releases);
        Button("Source").Click += (s, e) => Open(Updates.Repository);
        Button("Documents").Click += (s, e) => Documents();
        Button("Details").Click += (s, e) => TextWindow("Details", details);
        window.Closing += (s, e) => { if (busy) { e.Cancel=true; status.Text="Wait for the current operation, or cancel the download."; } };
        window.Loaded += async (s, e) => { try { var paths=await Task.Run(()=>SteamFinder.Find()); folder.Text=initialFolder ?? paths.FirstOrDefault() ?? ""; if(folder.Text.Length>0) await Inspect(); else status.Text="Choose your game folder."; } catch(Exception error) { Failure(error); } if(!preview) await CheckUpdates(); };
    }
    internal void ShowDialog() => window.ShowDialog();
    internal static void ValidateUi()
    {
        var preview = new ModernSetup(true, null);
        var root=(FrameworkElement)preview.window.Content;
        root.Measure(new Size(1014, 751));
        root.Arrange(new Rect(0, 0, 1014, 751));
        root.UpdateLayout();
        var field=preview.Get<TextBox>("Folder"); var browse=preview.Button("Browse");
        var fieldBounds=field.TransformToAncestor(root).TransformBounds(new Rect(field.RenderSize));
        var browseBounds=browse.TransformToAncestor(root).TransformBounds(new Rect(browse.RenderSize));
        var tableBounds=preview.components.TransformToAncestor(root).TransformBounds(new Rect(preview.components.RenderSize));
        if (field.ActualHeight < 41 || Math.Abs(fieldBounds.Bottom-browseBounds.Bottom)>1 || tableBounds.Top-fieldBounds.Bottom < 35) throw new InvalidOperationException("The game location controls are clipped or overlap the components section.");
        preview.window.Close();
    }
    private void Navigate(int index)
    {
        Get<TabControl>("Pages").SelectedIndex=index;
        string[] titles={"Your game","Updates","About Cult Together"};
        string[] subtitles={"Everything you need for your next run together.","Keep your co-op setup current.","The projects and people behind your setup."};
        Get<TextBlock>("PageTitle").Text=titles[index]; Get<TextBlock>("PageSubtitle").Text=subtitles[index];
        string[] names={"NavSetup","NavUpdates","NavAbout"};
        for(int i=0;i<names.Length;i++) { Button(names[i]).Background=new SolidColorBrush(i==index?Color.FromRgb(43,43,49):Colors.Transparent); Button(names[i]).Foreground=new SolidColorBrush(i==index?Color.FromRgb(244,241,243):Color.FromRgb(166,165,175)); }
    }
    private static void Open(string target) => Process.Start(new ProcessStartInfo(target) { UseShellExecute=true });
    private void Busy(bool value)
    {
        busy=value;
        foreach(string name in new[]{"Browse","Check","Install","Repair","Remove","UpdateCheck"}) Button(name).IsEnabled=!value;
        folder.IsEnabled=!value; Button("Download").IsEnabled=!value && update?.Available==true;
        progress.IsIndeterminate=true; progress.Visibility=value?Visibility.Visible:Visibility.Collapsed;
    }
    private void Report(string message) => window.Dispatcher.BeginInvoke(new Action(()=> { status.Text=message; details+=message+"\r\n"; }));
    private void Failure(Exception error) { status.Text="Couldn't complete the operation. See Details."; details+=error+"\r\n"; MessageBox.Show(window,error.Message,"Cult Together",MessageBoxButton.OK,MessageBoxImage.Information); }
    private async Task Inspect()
    {
        if(busy)return; Busy(true); var path=folder.Text;
        try { var report=await Task.Run(()=>Installer.Inspect(path)); components.ItemsSource=report.Rows.Select(row=>new SetupRow{Name=row[0],Version=row[1],Status=row[2]}).ToArray(); ready=report.Healthy; Button("Install").Content=ready?"Play via Steam":"Install bundle"; Get<TextBlock>("HeroStatus").Text=ready?"Your setup is ready":"Setup needs attention"; Get<System.Windows.Shapes.Ellipse>("ReadyDot").Fill=new SolidColorBrush(ready?Color.FromRgb(169,205,184):Color.FromRgb(222,172,122)); status.Text=ready?"Ready to play · Setup "+report.SetupId:report.Compatible?"Some components need attention. Use Repair.":"Game compatibility needs attention. See Details."; details=report.Detail; }
        catch(Exception error){Failure(error);}finally{Busy(false);}
    }
    private async Task Install(bool repair)
    {
        if(busy)return;if(preview){status.Text="Preview: no files changed.";return;} Busy(true);var path=folder.Text;details="";
        try { var result=await Task.Run(()=>Installer.Install(path,Report)); backupFolder=result.BackupFolder; details+="Backup: "+backupFolder+"\r\n"; ready=true;Button("Install").Content="Play via Steam";status.Text=repair?"Repair complete. Ready to play.":"Installed. Ready to play."; }
        catch(Exception error){Failure(error);}finally{Busy(false);} await Inspect();
    }
    private async Task Remove()
    {
        if(busy)return;if(preview){status.Text="Preview: no files changed.";return;}
        if(MessageBox.Show(window,"Remove Cult Together changes and restore the previous files?\r\n\r\nSaves, unrelated mods and files changed since installation are kept. Pre-existing mods are restored.","Uninstall Cult Together",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        Busy(true);var path=folder.Text;
        try { var result=await Task.Run(()=>Installer.Uninstall(path,Report));backupFolder=result.BackupFolder;ready=false;Button("Install").Content="Install bundle";status.Text="Uninstalled · "+result.Removed+" removed, "+result.Restored+" restored, "+result.Skipped.Count+" changed files kept."; details=status.Text+"\r\nBackup: "+backupFolder+"\r\nKept:\r\n"+string.Join("\r\n",result.Skipped); }
        catch(Exception error){Failure(error);}finally{Busy(false);}
    }
    private async Task CheckUpdates()
    {
        if(busy)return;Button("UpdateCheck").IsEnabled=false;Get<TextBlock>("UpdateStatus").Text="Checking…";
        update=await Updates.Check();Get<TextBlock>("UpdateStatus").Text=update.Message;Get<TextBlock>("UpdateDetail").Text=update.Detail;notes.Text=update.Notes??"";Button("UpdateCheck").IsEnabled=!busy;Button("Download").IsEnabled=!busy&&update.Available;
    }
    private async Task Download()
    {
        if(busy||update?.Available!=true)return;if(preview){status.Text="Preview: download disabled.";return;} Busy(true);cancellation=new CancellationTokenSource(TimeSpan.FromMinutes(3));Button("Cancel").Visibility=Visibility.Visible;progress.IsIndeterminate=false;
        try { var path=await Updates.Download(update,new Progress<int>(value=>{progress.Value=value;status.Text="Downloading update · "+value+"%";}),cancellation.Token);status.Text="Verified. Opening update…";Process.Start(new ProcessStartInfo(path,"--game-folder \""+folder.Text.Replace("\"","")+"\""){UseShellExecute=true});Busy(false);window.Close(); }
        catch(OperationCanceledException){status.Text="Download cancelled. No update applied.";}catch(Exception error){Failure(error);}finally{cancellation.Dispose();cancellation=null;Button("Cancel").Visibility=Visibility.Collapsed;Busy(false);}
    }
    private void TextWindow(string title,string text)
    {
        var dialog=new Window{Title=title,Width=720,Height=470,Owner=window,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=window.Background,Foreground=window.Foreground,Resources=window.Resources};
        dialog.Content=new TextBox{Text=text,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(20)};dialog.ShowDialog();
    }
    private void Documents()
    {
        var dialog=new Window{Title="Credits and documents",Width=740,Height=530,Owner=window,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=window.Background,Foreground=window.Foreground,Resources=window.Resources};
        var grid=new Grid{Margin=new Thickness(24)};grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});grid.RowDefinitions.Add(new RowDefinition());
        var buttons=new WrapPanel{Margin=new Thickness(0,0,0,20)};grid.Children.Add(buttons);
        var text=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};Grid.SetRow(text,1);grid.Children.Add(text);
        string[] titles={"BepInEx license","COTL API README","Flock guide"};string[] sources={"FlockSetup.Licenses.BepInEx.txt","FlockSetup.Docs.CotlApi.txt","FlockSetup.Docs.Flock.txt"};
        for(int i=0;i<titles.Length;i++) { string resource=sources[i];var button=new Button{Content=titles[i],Margin=new Thickness(0,0,10,0)};button.Click+=(s,e)=>text.Text=Theme.Resource(resource);buttons.Children.Add(button); }
        text.Text=Theme.Resource(sources[0]);dialog.Content=grid;dialog.ShowDialog();
    }
}
