using System;
using System.Diagnostics;
using System.Drawing;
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

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new StartupForm(app, root));
    }
}

internal sealed class StartupForm : Form
{
    private readonly string _appPath;
    private readonly string _root;
    private readonly Label _message;
    private readonly ProgressBar _progress;
    private readonly Timer _timer;
    private Process _process;
    private DateTime _startedAt;

    public StartupForm(string appPath, string root)
    {
        _appPath = appPath;
        _root = root;

        Text = "游戏资料管理器";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(390, 112);
        MaximizeBox = false;
        MinimizeBox = false;
        ControlBox = false;
        ShowInTaskbar = false;
        Font = new Font("Microsoft YaHei UI", 9F);

        _message = new Label();
        _message.Text = "正在启动游戏资料管理器…";
        _message.Dock = DockStyle.Top;
        _message.Height = 52;
        _message.TextAlign = ContentAlignment.MiddleCenter;
        _message.Font = new Font("Microsoft YaHei UI", 11F);
        Controls.Add(_message);

        _progress = new ProgressBar();
        _progress.Style = ProgressBarStyle.Marquee;
        _progress.MarqueeAnimationSpeed = 28;
        _progress.Dock = DockStyle.Bottom;
        _progress.Height = 18;
        Controls.Add(_progress);

        _timer = new Timer();
        _timer.Interval = 150;
        _timer.Tick += CheckApplicationStarted;
        Shown += StartApplication;
        FormClosed += delegate
        {
            _timer.Stop();
            _timer.Dispose();
            if (_process != null) _process.Dispose();
        };
    }

    private void StartApplication(object sender, EventArgs e)
    {
        try
        {
            ProcessStartInfo startInfo = new ProcessStartInfo();
            startInfo.FileName = _appPath;
            startInfo.WorkingDirectory = Path.GetDirectoryName(_appPath);
            startInfo.UseShellExecute = false;

            _process = Process.Start(startInfo);
            if (_process == null)
                throw new InvalidOperationException("Windows did not return a process handle.");

            _startedAt = DateTime.UtcNow;
            _timer.Start();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "无法启动游戏资料管理器。\r\n\r\n" + ex.Message,
                "启动失败",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            Close();
        }
    }

    private void CheckApplicationStarted(object sender, EventArgs e)
    {
        try
        {
            if (_process == null)
            {
                Close();
                return;
            }

            _process.Refresh();
            if (_process.HasExited)
            {
                _timer.Stop();
                MessageBox.Show(
                    "游戏资料管理器启动后立即退出。\r\n请检查启动日志：\r\n" +
                    Path.Combine(_root, "conf", "Logs", "startup-" + DateTime.Now.ToString("yyyyMMdd") + ".log"),
                    "启动失败",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                Close();
                return;
            }

            if (_process.MainWindowHandle != IntPtr.Zero)
            {
                _timer.Stop();
                Close();
                return;
            }

            if (DateTime.UtcNow - _startedAt > TimeSpan.FromSeconds(45))
            {
                _timer.Stop();
                MessageBox.Show(
                    "游戏资料管理器仍未显示主窗口。请稍后查看启动日志：\r\n" +
                    Path.Combine(_root, "conf", "Logs", "startup-" + DateTime.Now.ToString("yyyyMMdd") + ".log"),
                    "启动时间过长",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                Close();
            }
        }
        catch (Exception ex)
        {
            _timer.Stop();
            MessageBox.Show("检查启动状态时发生错误：\r\n" + ex.Message,
                "启动失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
        }
    }
}
