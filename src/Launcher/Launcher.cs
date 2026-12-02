using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

internal static class Launcher
{
    [STAThread]
    private static void Main()
    {
        string root = AppDomain.CurrentDomain.BaseDirectory;
        string app = Path.Combine(root, "App", "GameMetadataManager.exe");

        if (!File.Exists(app))
        {
            MessageBox.Show(
                "Cannot find App\\GameMetadataManager.exe. Please keep the App folder next to this launcher.",
                "Game Metadata Manager",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = app,
                WorkingDirectory = Path.GetDirectoryName(app),
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "The application could not be started.\r\n\r\n" + ex.Message,
                "Game Metadata Manager",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }
}
