using System;
using System.Diagnostics;
using System.ComponentModel;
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
                "找不到 App\\GameMetadataManager.exe。请确保 App 文件夹与 GMM.exe 位于同一目录。",
                "游戏资料管理器",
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
    private readonly string _logPath;
    private readonly Label _message;
    private readonly ProgressBar _progress;
    private readonly Timer _timer;
    private Process _process;
    private DateTime _startedAt;

    public StartupForm(string appPath, string root)
    {
        _appPath = appPath;
        _root = root;
        _logPath = Path.Combine(_root, "conf", "Logs", "startup-" + DateTime.Now.ToString("yyyyMMdd") + ".log");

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

    private void WriteLog(string message)
    {
        string line = "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "] " + message + Environment.NewLine;
        try
        {
            string directory = Path.GetDirectoryName(_logPath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);
            File.AppendAllText(_logPath, line);
        }
        catch
        {
            try
            {
                string fallback = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "GameMetadataManager", "Logs");
                Directory.CreateDirectory(fallback);
                File.AppendAllText(Path.Combine(fallback, Path.GetFileName(_logPath)), line);
            }
            catch
            {
                // Logging must never prevent the application from starting.
            }
        }
    }

    private async void StartApplication(object sender, EventArgs e)
    {
        try
        {
            WriteLog("启动器开始启动主程序。");
            WriteLog("程序路径：" + _appPath);
            WriteLog("工作目录：" + Path.GetDirectoryName(_appPath));

            ProcessStartInfo startInfo = new ProcessStartInfo();
            startInfo.FileName = _appPath;
            startInfo.WorkingDirectory = Path.GetDirectoryName(_appPath);
            startInfo.UseShellExecute = false;

            // Windows Defender, indexers, and file synchronization software can
            // temporarily hold the freshly installed executable. Allow a longer,
            // non-blocking retry window while keeping the startup dialog responsive.
            const int maxAttempts = 20;
            for (var attempt = 1; attempt <= maxAttempts; attempt++)
            {
                Win32Exception retryException = null;
                try
                {
                    WriteLog("启动主程序尝试 " + attempt + "/" + maxAttempts + "。");
                    _process = Process.Start(startInfo);
                    break;
                }
                catch (Win32Exception ex)
                {
                    if ((ex.NativeErrorCode == 32 || ex.NativeErrorCode == 33) && attempt < maxAttempts)
                    {
                        WriteLog("主程序文件暂时被其他进程占用（Win32 错误 " + ex.NativeErrorCode +
                            "），500 毫秒后重试：" + ex.Message);
                        retryException = ex;
                    }
                    else
                    {
                        throw;
                    }
                }

                // C# compiler used for the .NET Framework launcher does not allow
                // await inside catch clauses; delay after leaving the catch block.
                if (retryException != null)
                    await System.Threading.Tasks.Task.Delay(500);
            }

            if (_process == null)
                throw new InvalidOperationException("等待约 10 秒并重试后仍无法启动主程序；请检查启动日志中的 Win32 错误及文件占用进程。");

            _startedAt = DateTime.UtcNow;
            WriteLog("主程序进程已创建，PID=" + _process.Id + "。");
            _timer.Start();
        }
        catch (Exception ex)
        {
            WriteLog("启动主程序时发生异常：" + ex);
            MessageBox.Show(
                "无法启动游戏资料管理器。\r\n\r\n" + ex.Message + "\r\n\r\n日志：" + _logPath,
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
                WriteLog("启动检查失败：进程句柄为空。");
                Close();
                return;
            }

            _process.Refresh();
            if (_process.HasExited)
            {
                int exitCode = _process.ExitCode;
                _timer.Stop();
                WriteLog("主程序在主窗口显示前退出，ExitCode=" + exitCode + "，运行时长=" +
                    (DateTime.UtcNow - _startedAt).TotalMilliseconds.ToString("0") + " ms。");
                MessageBox.Show(
                    "游戏资料管理器启动后立即退出。\r\n请检查启动日志：\r\n" + _logPath +
                    "\r\n\r\n退出代码：" + exitCode,
                    "启动失败",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                Close();
                return;
            }

            IntPtr mainWindow = _process.MainWindowHandle;
            if (mainWindow != IntPtr.Zero)
            {
                _timer.Stop();
                WriteLog("主窗口已创建，句柄=" + mainWindow + "，启动耗时=" +
                    (DateTime.UtcNow - _startedAt).TotalMilliseconds.ToString("0") + " ms。");
                Close();
                return;
            }

            if (DateTime.UtcNow - _startedAt > TimeSpan.FromSeconds(45))
            {
                _timer.Stop();
                WriteLog("等待主窗口超时（45 秒）。进程仍在运行。");
                MessageBox.Show(
                    "游戏资料管理器仍未显示主窗口。请检查启动日志：\r\n" + _logPath,
                    "启动时间过长",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                Close();
            }
        }
        catch (Exception ex)
        {
            _timer.Stop();
            WriteLog("检查主程序状态时发生异常：" + ex);
            MessageBox.Show("检查启动状态时发生错误：\r\n" + ex.Message + "\r\n\r\n日志：" + _logPath,
                "启动失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
        }
    }
}
