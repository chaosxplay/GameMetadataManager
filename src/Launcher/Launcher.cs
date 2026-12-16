using System;
using System.Diagnostics;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Reflection;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Globalization;
using System.Linq;
using System.Collections.Generic;
using System.Text;

[assembly: AssemblyTitle("Game Metadata Manager")]
[assembly: AssemblyProduct("Game Metadata Manager")]
[assembly: AssemblyVersion("0.2.0.0")]
[assembly: AssemblyFileVersion("0.2.0.0")]
[assembly: AssemblyInformationalVersion("0.2.0.0")]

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
                "App\\GameMetadataManager.exe was not found. Make sure the App folder is next to GMM.exe.",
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


internal static class FileLockDiagnostics
{
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct UniqueProcess
    {
        public int ProcessId;
        public System.Runtime.InteropServices.ComTypes.FILETIME StartTime;
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    private struct ProcessInfo
    {
        public UniqueProcess Process;
        [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst=256)]
        public string AppName;
        [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst=64)]
        public string ServiceName;
        public int AppType;
        public uint AppStatus;
        public uint SessionId;
        [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
        public bool Restartable;
    }

    [System.Runtime.InteropServices.DllImport("rstrtmgr.dll", CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern int RmStartSession(out uint handle, int flags, System.Text.StringBuilder key);
    [System.Runtime.InteropServices.DllImport("rstrtmgr.dll", CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern int RmRegisterResources(uint handle, uint fileCount, string[] files, uint appCount, UniqueProcess[] apps, uint serviceCount, string[] services);
    [System.Runtime.InteropServices.DllImport("rstrtmgr.dll")]
    private static extern int RmGetList(uint handle, out uint needed, ref uint count, [System.Runtime.InteropServices.In, System.Runtime.InteropServices.Out] ProcessInfo[] infos, ref uint reasons);
    [System.Runtime.InteropServices.DllImport("rstrtmgr.dll")]
    private static extern int RmEndSession(uint handle);

    public static void Log(string path, Action<string> write)
    {
        uint handle = 0;
        bool started = false;
        try
        {
            var key = new System.Text.StringBuilder(33);
            int rc = RmStartSession(out handle, 0, key);
            if (rc != 0) { write("占用诊断：无法启动 Restart Manager，错误码=" + rc); return; }
            started = true;
            rc = RmRegisterResources(handle, 1, new[] { path }, 0, null, 0, null);
            if (rc != 0) { write("占用诊断：登记文件失败，错误码=" + rc); return; }

            uint needed, count = 0, reasons = 0;
            rc = RmGetList(handle, out needed, ref count, null, ref reasons);
            if (rc != 234 && rc != 0) { write("占用诊断：查询失败，错误码=" + rc); return; }
            if (needed == 0) { write("占用诊断：Restart Manager 未发现登记的占用进程（不代表没有文件锁）。"); return; }

            var list = new ProcessInfo[needed];
            count = needed;
            rc = RmGetList(handle, out needed, ref count, list, ref reasons);
            if (rc != 0) { write("占用诊断：读取进程列表失败，错误码=" + rc); return; }
            for (int i = 0; i < count; i++)
            {
                int pid = list[i].Process.ProcessId;
                try
                {
                    using (var p = Process.GetProcessById(pid))
                        write("占用诊断：进程=" + p.ProcessName + "，PID=" + pid + "，Restart Manager=" + list[i].AppName);
                }
                catch { write("占用诊断：PID=" + pid + "，Restart Manager=" + list[i].AppName + "（无法读取进程名称）"); }
            }
        }
        catch (Exception ex) { write("占用诊断异常：" + ex.Message); }
        finally { if (started) { int rc = RmEndSession(handle); if (rc != 0) write("占用诊断：结束会话失败，错误码=" + rc); } }
    }
}

internal sealed class StartupForm : Form
{
    private readonly string _appPath;
    private readonly string _root;
    private readonly string _logPath;
    private readonly PictureBox _splash;
    private readonly Timer _timer;
    private Process _process;
    private FileStream _assemblyGuard;
    private DateTime _startedAt;
    private DateTime _splashShownAt;
    private const int WsExLayered = 0x00080000;
    private const int UlwAlpha = 0x00000002;
    private const byte AcSrcOver = 0x00;
    private const byte AcSrcAlpha = 0x01;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint { public int X; public int Y; public NativePoint(int x, int y) { X = x; Y = y; } }
    [StructLayout(LayoutKind.Sequential)]
    private struct NativeSize { public int Width; public int Height; public NativeSize(int width, int height) { Width = width; Height = height; } }
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct BlendFunction { public byte BlendOp; public byte BlendFlags; public byte SourceConstantAlpha; public byte AlphaFormat; }
    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public uint Size;
        public int Width;
        public int Height;
        public ushort Planes;
        public ushort BitCount;
        public uint Compression;
        public uint SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public uint ClrUsed;
        public uint ClrImportant;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo { public BitmapInfoHeader Header; public uint Color; }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref NativePoint pptDst, ref NativeSize psize, IntPtr hdcSrc, ref NativePoint pptSrc, int crKey, ref BlendFunction pblend, int dwFlags);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BitmapInfo info, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr hObject);

    protected override CreateParams CreateParams
    {
        get { CreateParams cp = base.CreateParams; cp.ExStyle |= WsExLayered; return cp; }
    }

    private void ApplyTransparentSplash(object sender, EventArgs e)
    {
        IntPtr screenDc = IntPtr.Zero, memoryDc = IntPtr.Zero, bitmapHandle = IntPtr.Zero, oldBitmap = IntPtr.Zero;
        BitmapData imageData = null;
        try
        {
            screenDc = GetDC(IntPtr.Zero);
            memoryDc = CreateCompatibleDC(screenDc);

            // Use a top-down 32-bit DIB so the PNG's premultiplied BGRA alpha
            // bytes are copied unchanged. GetHbitmap() can discard per-pixel alpha.
            BitmapInfo bitmapInfo = new BitmapInfo();
            bitmapInfo.Header.Size = (uint)Marshal.SizeOf(typeof(BitmapInfoHeader));
            bitmapInfo.Header.Width = _splash.Image.Width;
            bitmapInfo.Header.Height = -_splash.Image.Height;
            bitmapInfo.Header.Planes = 1;
            bitmapInfo.Header.BitCount = 32;
            bitmapInfo.Header.Compression = 0; // BI_RGB
            IntPtr dibBits;
            bitmapHandle = CreateDIBSection(memoryDc, ref bitmapInfo, 0, out dibBits, IntPtr.Zero, 0);
            if (bitmapHandle == IntPtr.Zero || dibBits == IntPtr.Zero)
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(), "无法创建透明启动画面位图。");

            Bitmap splashBitmap = (Bitmap)_splash.Image;
            Rectangle imageBounds = new Rectangle(0, 0, splashBitmap.Width, splashBitmap.Height);
            imageData = splashBitmap.LockBits(imageBounds, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            int rowBytes = splashBitmap.Width * 4;
            byte[] row = new byte[rowBytes];
            for (int y = 0; y < splashBitmap.Height; y++)
            {
                IntPtr sourceRow = IntPtr.Add(imageData.Scan0, y * imageData.Stride);
                Marshal.Copy(sourceRow, row, 0, rowBytes);
                Marshal.Copy(row, 0, IntPtr.Add(dibBits, y * rowBytes), rowBytes);
            }
            splashBitmap.UnlockBits(imageData);
            imageData = null;

            oldBitmap = SelectObject(memoryDc, bitmapHandle);
            NativePoint destination = new NativePoint(Left, Top);
            NativePoint source = new NativePoint(0, 0);
            NativeSize size = new NativeSize(ClientSize.Width, ClientSize.Height);
            BlendFunction blend = new BlendFunction { BlendOp = AcSrcOver, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = AcSrcAlpha };
            if (!UpdateLayeredWindow(Handle, screenDc, ref destination, ref size, memoryDc, ref source, 0, ref blend, UlwAlpha))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(), "无法应用启动画面的透明通道。");
        }
        catch (Exception ex)
        {
            WriteLog("应用启动画面透明通道失败：" + ex);
            MessageBox.Show(LauncherText.Display("无法显示启动画面：\r\n" + ex.Message), LauncherText.Display("启动器错误"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
        }
        finally
        {
            if (imageData != null)
            {
                try { ((Bitmap)_splash.Image).UnlockBits(imageData); } catch { }
            }
            if (oldBitmap != IntPtr.Zero) SelectObject(memoryDc, oldBitmap);
            if (bitmapHandle != IntPtr.Zero) DeleteObject(bitmapHandle);
            if (memoryDc != IntPtr.Zero) DeleteDC(memoryDc);
            if (screenDc != IntPtr.Zero) ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    public StartupForm(string appPath, string root)
    {
        _appPath = appPath;
        _root = root;
        _logPath = Path.Combine(_root, "conf", "Logs", "startup-" + DateTime.Now.ToString("yyyyMMdd") + ".log");

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = false;
        TopMost = true; // Keep the splash above the main window until the minimum display time has elapsed.
        BackColor = Color.Black;

        // The splash image is embedded in GMM.exe and cannot be replaced externally.
        using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("GameMetadataManager.Splash.png"))
        {
            if (stream == null) throw new InvalidOperationException("GMM.exe 内未找到嵌入式启动画面资源。");
            using (var source = Image.FromStream(stream))
            {
                _splash = new PictureBox();
                _splash.Image = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppPArgb);
                using (var graphics = Graphics.FromImage(_splash.Image))
                {
                    graphics.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                    graphics.DrawImage(source, new Rectangle(0, 0, source.Width, source.Height));
                }
            }
        }
        ClientSize = _splash.Image.Size;
        Shown += delegate { _splashShownAt = DateTime.UtcNow; };
        Shown += ApplyTransparentSplash;

        _timer = new Timer();
        _timer.Interval = 150;
        _timer.Tick += CheckApplicationStarted;
        Shown += StartApplication;
        FormClosed += delegate
        {
            _timer.Stop();
            _timer.Dispose();
            if (_process != null) _process.Dispose();
            if (_splash.Image != null) _splash.Image.Dispose();
            if (_assemblyGuard != null) _assemblyGuard.Dispose();
        };
    }

    private void WriteLog(string message)
    {
        message = LauncherText.Display(message);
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

            // The native launcher can start even while the managed entry assembly is
            // locked. Keep a compatible shared-read handle on the DLL until the main
            // window appears, so a conflicting exclusive lock cannot race the CLR load.
            string assemblyPath = Path.ChangeExtension(_appPath, ".dll");
            if (!File.Exists(assemblyPath))
                throw new FileNotFoundException("找不到主程序程序集：" + assemblyPath, assemblyPath);

            const int assemblyAttempts = 20;
            for (var attempt = 1; attempt <= assemblyAttempts; attempt++)
            {
                IOException retryException = null;
                try
                {
                    _assemblyGuard = new FileStream(
                        assemblyPath, FileMode.Open, FileAccess.Read,
                        FileShare.ReadWrite | FileShare.Delete);
                    WriteLog("主程序 DLL 已成功打开并保持共享读取句柄：" + assemblyPath);
                    break;
                }
                catch (IOException ex)
                {
                    int nativeCode = ex.HResult & 0xFFFF;
                    if ((nativeCode == 32 || nativeCode == 33) && attempt < assemblyAttempts)
                    {
                        WriteLog("主程序 DLL 暂时被其他进程占用（Win32 错误 " + nativeCode +
                            "），500 毫秒后重试：" + ex.Message);
                        if (attempt == 1) FileLockDiagnostics.Log(assemblyPath, WriteLog);
                        retryException = ex;
                    }
                    else
                    {
                        throw;
                    }
                }

                if (retryException != null)
                    await System.Threading.Tasks.Task.Delay(500);
            }

            if (_assemblyGuard == null)
                throw new IOException("等待约 10 秒并重试后，主程序 DLL 仍被其他进程占用。请查看启动日志中的占用诊断。");

            ProcessStartInfo startInfo = new ProcessStartInfo();
            startInfo.FileName = _appPath;
            startInfo.WorkingDirectory = Path.GetDirectoryName(_appPath);
            startInfo.UseShellExecute = false;

            // The executable itself may also be temporarily locked during startup.
            // Keep the existing non-blocking retry behavior for that separate case.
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
                        if (attempt == 1) FileLockDiagnostics.Log(_appPath, WriteLog);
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
                LauncherText.Display("无法启动游戏资料管理器。\r\n\r\n" + ex.Message + "\r\n\r\n日志：" + _logPath),
                LauncherText.Display("启动失败"),
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            Close();
        }
    }

    private async void CheckApplicationStarted(object sender, EventArgs e)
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
                    LauncherText.Display("游戏资料管理器启动后立即退出。\r\n请检查启动日志：\r\n" + _logPath +
                    "\r\n\r\n退出代码：" + exitCode),
                    LauncherText.Display("启动失败"),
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

                // Keep the splash visible for at least two seconds in total.
                // If startup already took longer, close it immediately.
                TimeSpan remaining = TimeSpan.FromSeconds(2) - (DateTime.UtcNow - _splashShownAt);
                if (remaining > TimeSpan.Zero)
                {
                    WriteLog("启动画面尚未显示满 2 秒，继续显示 " +
                        remaining.TotalMilliseconds.ToString("0") + " ms。");
                    await System.Threading.Tasks.Task.Delay(remaining);
                }
                WriteLog("启动画面显示时长=" + (DateTime.UtcNow - _splashShownAt).TotalMilliseconds.ToString("0") + " ms。");
                Close();
                return;
            }

            if (DateTime.UtcNow - _startedAt > TimeSpan.FromSeconds(45))
            {
                _timer.Stop();
                WriteLog("等待主窗口超时（45 秒）。进程仍在运行。");
                MessageBox.Show(
                    LauncherText.Display("游戏资料管理器仍未显示主窗口。请检查启动日志：\r\n" + _logPath),
                    LauncherText.Display("启动时间过长"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                Close();
            }
        }
        catch (Exception ex)
        {
            _timer.Stop();
            WriteLog("检查主程序状态时发生异常：" + ex);
            MessageBox.Show(LauncherText.Display("检查启动状态时发生错误：\r\n" + ex.Message + "\r\n\r\n日志：" + _logPath),
                LauncherText.Display("启动失败"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
        }
    }
}


internal static class LauncherText
{
    private static readonly KeyValuePair<string, string>[] EnglishTranslations =
    {
        new KeyValuePair<string, string>("占用诊断：", "File-lock diagnostic: "),
        new KeyValuePair<string, string>("无法启动 Restart Manager，错误码=", "Unable to start Restart Manager, error code="),
        new KeyValuePair<string, string>("登记文件失败，错误码=", "Failed to register file, error code="),
        new KeyValuePair<string, string>("查询失败，错误码=", "Query failed, error code="),
        new KeyValuePair<string, string>("Restart Manager 未发现登记的占用进程（不代表没有文件锁）。", "Restart Manager found no registered locking process (this does not rule out a file lock)."),
        new KeyValuePair<string, string>("读取进程列表失败，错误码=", "Failed to read the process list, error code="),
        new KeyValuePair<string, string>("进程=", "Process="),
        new KeyValuePair<string, string>("，PID=", ", PID="),
        new KeyValuePair<string, string>("，Restart Manager=", ", Restart Manager="),
        new KeyValuePair<string, string>("（无法读取进程名称）", "(unable to read process name)"),
        new KeyValuePair<string, string>("占用诊断异常：", "File-lock diagnostic exception: "),
        new KeyValuePair<string, string>("结束会话失败，错误码=", "Failed to end session, error code="),
        new KeyValuePair<string, string>("无法创建透明启动画面位图。", "Unable to create the transparent splash-screen bitmap."),
        new KeyValuePair<string, string>("无法应用启动画面的透明通道。", "Unable to apply the splash-screen alpha channel."),
        new KeyValuePair<string, string>("应用启动画面透明通道失败：", "Failed to apply splash-screen transparency: "),
        new KeyValuePair<string, string>("无法显示启动画面：", "Unable to display the splash screen: "),
        new KeyValuePair<string, string>("启动器错误", "Launcher Error"),
        new KeyValuePair<string, string>("GMM.exe 内未找到嵌入式启动画面资源。", "The embedded splash-screen resource was not found in GMM.exe."),
        new KeyValuePair<string, string>("启动器开始启动主程序。", "Launcher is starting the main application."),
        new KeyValuePair<string, string>("程序路径：", "Application path: "),
        new KeyValuePair<string, string>("工作目录：", "Working directory: "),
        new KeyValuePair<string, string>("找不到主程序程序集：", "Main application assembly not found: "),
        new KeyValuePair<string, string>("主程序 DLL 已成功打开并保持共享读取句柄：", "Main application DLL opened; shared read handle retained: "),
        new KeyValuePair<string, string>("主程序 DLL 暂时被其他进程占用（Win32 错误 ", "Main application DLL is temporarily locked by another process (Win32 error "),
        new KeyValuePair<string, string>("主程序文件暂时被其他进程占用（Win32 错误 ", "Main application file is temporarily locked by another process (Win32 error "),
        new KeyValuePair<string, string>("），500 毫秒后重试：", "); retrying in 500 ms: "),
        new KeyValuePair<string, string>("等待约 10 秒并重试后，主程序 DLL 仍被其他进程占用。请查看启动日志中的占用诊断。", "The main application DLL is still locked after approximately 10 seconds of retries. See the startup log for file-lock diagnostics."),
        new KeyValuePair<string, string>("启动主程序尝试 ", "Main application launch attempt "),
        new KeyValuePair<string, string>("等待约 10 秒并重试后仍无法启动主程序；请检查启动日志中的 Win32 错误及文件占用进程。", "The main application could not be started after approximately 10 seconds of retries; check the startup log for Win32 errors and locking processes."),
        new KeyValuePair<string, string>("主程序进程已创建，PID=", "Main application process created, PID="),
        new KeyValuePair<string, string>("启动主程序时发生异常：", "Exception while starting the main application: "),
        new KeyValuePair<string, string>("无法启动游戏资料管理器。", "Unable to start Game Metadata Manager."),
        new KeyValuePair<string, string>("日志：", "Log: "),
        new KeyValuePair<string, string>("启动失败", "Startup Failed"),
        new KeyValuePair<string, string>("启动检查失败：进程句柄为空。", "Startup check failed: process handle is null."),
        new KeyValuePair<string, string>("主程序在主窗口显示前退出，ExitCode=", "Main application exited before its main window appeared, ExitCode="),
        new KeyValuePair<string, string>("，运行时长=", ", runtime="),
        new KeyValuePair<string, string>("游戏资料管理器启动后立即退出。", "Game Metadata Manager exited immediately after startup."),
        new KeyValuePair<string, string>("请检查启动日志：", "Check the startup log:"),
        new KeyValuePair<string, string>("退出代码：", "Exit code: "),
        new KeyValuePair<string, string>("主窗口已创建，句柄=", "Main window created, handle="),
        new KeyValuePair<string, string>("，启动耗时=", ", startup time="),
        new KeyValuePair<string, string>("启动画面尚未显示满 2 秒，继续显示 ", "Splash screen has not been visible for 2 seconds; continuing for "),
        new KeyValuePair<string, string>("启动画面显示时长=", "Splash screen display duration="),
        new KeyValuePair<string, string>("等待主窗口超时（45 秒）。进程仍在运行。", "Timed out waiting for the main window (45 seconds). The process is still running."),
        new KeyValuePair<string, string>("游戏资料管理器仍未显示主窗口。", "Game Metadata Manager has not displayed its main window."),
        new KeyValuePair<string, string>("启动时间过长", "Startup Timed Out"),
        new KeyValuePair<string, string>("检查主程序状态时发生异常：", "Exception while checking main application status: "),
        new KeyValuePair<string, string>("检查启动状态时发生错误：", "Error while checking startup status: ")
    };

    private const uint LCMAP_TRADITIONAL_CHINESE = 0x04000000;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int LCMapStringEx(
        string lpLocaleName, uint dwMapFlags, string lpSrcStr, int cchSrc,
        StringBuilder lpDestStr, int cchDest, IntPtr lpVersionInformation,
        IntPtr lpReserved, IntPtr sortHandle);

    public static string Display(string value)
    {
        if (string.IsNullOrEmpty(value)) return value ?? string.Empty;
        var culture = CultureInfo.CurrentUICulture.Name;
        if (culture.StartsWith("en", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var pair in EnglishTranslations.OrderByDescending(pair => pair.Key.Length))
                value = value.Replace(pair.Key, pair.Value, StringComparison.Ordinal);
            return value;
        }
        if (culture.Equals("zh-TW", StringComparison.OrdinalIgnoreCase) ||
            culture.Equals("zh-HK", StringComparison.OrdinalIgnoreCase) ||
            culture.Equals("zh-MO", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var required = LCMapStringEx("zh-TW", LCMAP_TRADITIONAL_CHINESE,
                    value, value.Length, null, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                if (required > 0)
                {
                    var output = new StringBuilder(required);
                    var written = LCMapStringEx("zh-TW", LCMAP_TRADITIONAL_CHINESE,
                        value, value.Length, output, output.Capacity,
                        IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                    if (written > 0) return output.ToString(0, written);
                }
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
        }
        return value;
    }
}
