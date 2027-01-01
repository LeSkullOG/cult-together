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
        Application.Run(new SetupForm(Array.IndexOf(args, "--preview") >= 0));
        return 0;
    }
}
