using System;
using System.Windows.Forms;
namespace FlockSetup;
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (Array.IndexOf(args, "--self-test") >= 0) return SelfTests.Run(args);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        int folderIndex = Array.IndexOf(args, "--game-folder");
        string folder = folderIndex >= 0 && folderIndex + 1 < args.Length ? args[folderIndex + 1] : null;
        new ModernSetup(Array.IndexOf(args, "--preview") >= 0, folder).ShowDialog();
        return 0;
    }
}
