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
using System.Reflection;
using System.Xml;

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
            if (rc != 0) { write(LauncherText.Get("Launcher_001") + rc); return; }
            started = true;
            rc = RmRegisterResources(handle, 1, new[] { path }, 0, null, 0, null);
            if (rc != 0) { write(LauncherText.Get("Launcher_002") + rc); return; }

            uint needed, count = 0, reasons = 0;
            rc = RmGetList(handle, out needed, ref count, null, ref reasons);
            if (rc != 234 && rc != 0) { write(LauncherText.Get("Launcher_003") + rc); return; }
            if (needed == 0) { write(LauncherText.Get("Launcher_004")); return; }

            var list = new ProcessInfo[needed];
            count = needed;
            rc = RmGetList(handle, out needed, ref count, list, ref reasons);
            if (rc != 0) { write(LauncherText.Get("Launcher_005") + rc); return; }
            for (int i = 0; i < count; i++)
            {
                int pid = list[i].Process.ProcessId;
                try
                {
                    using (var p = Process.GetProcessById(pid))
                        write(LauncherText.Get("Launcher_006") + p.ProcessName + "，PID=" + pid + "，Restart Manager=" + list[i].AppName);
                }
                catch { write(LauncherText.Get("Launcher_007") + pid + "，Restart Manager=" + list[i].AppName + LauncherText.Get("Launcher_008")); }
            }
        }
        catch (Exception ex) { write(LauncherText.Get("Launcher_009") + ex.Message); }
        finally { if (started) { int rc = RmEndSession(handle); if (rc != 0) write(LauncherText.Get("Launcher_010") + rc); } }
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
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(), LauncherText.Get("Launcher_011"));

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
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(), LauncherText.Get("Launcher_012"));
        }
        catch (Exception ex)
        {
            WriteLog(LauncherText.Get("Launcher_013") + ex);
            MessageBox.Show(LauncherText.Get("Launcher_014") + ex.Message, LauncherText.Get("Launcher_015"), MessageBoxButtons.OK, MessageBoxIcon.Error);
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
            if (stream == null) throw new InvalidOperationException(LauncherText.Get("Launcher_016"));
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
        message = message;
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
            WriteLog(LauncherText.Get("Launcher_017"));
            WriteLog(LauncherText.Get("Launcher_018") + _appPath);
            WriteLog(LauncherText.Get("Launcher_019") + Path.GetDirectoryName(_appPath));

            // The native launcher can start even while the managed entry assembly is
            // locked. Keep a compatible shared-read handle on the DLL until the main
            // window appears, so a conflicting exclusive lock cannot race the CLR load.
            string assemblyPath = Path.ChangeExtension(_appPath, ".dll");
            if (!File.Exists(assemblyPath))
                throw new FileNotFoundException(LauncherText.Get("Launcher_020") + assemblyPath, assemblyPath);

            const int assemblyAttempts = 20;
            for (var attempt = 1; attempt <= assemblyAttempts; attempt++)
            {
                IOException retryException = null;
                try
                {
                    _assemblyGuard = new FileStream(
                        assemblyPath, FileMode.Open, FileAccess.Read,
                        FileShare.ReadWrite | FileShare.Delete);
                    WriteLog(LauncherText.Get("Launcher_021") + assemblyPath);
                    break;
                }
                catch (IOException ex)
                {
                    int nativeCode = ex.HResult & 0xFFFF;
                    if ((nativeCode == 32 || nativeCode == 33) && attempt < assemblyAttempts)
                    {
                        WriteLog(LauncherText.Get("Launcher_022") + nativeCode +
                            LauncherText.Get("Launcher_023") + ex.Message);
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
                throw new IOException(LauncherText.Get("Launcher_024"));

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
                    WriteLog(LauncherText.Get("Launcher_025") + attempt + "/" + maxAttempts + "。");
                    _process = Process.Start(startInfo);
                    break;
                }
                catch (Win32Exception ex)
                {
                    if ((ex.NativeErrorCode == 32 || ex.NativeErrorCode == 33) && attempt < maxAttempts)
                    {
                        WriteLog(LauncherText.Get("Launcher_026") + ex.NativeErrorCode +
                            LauncherText.Get("Launcher_023") + ex.Message);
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
                throw new InvalidOperationException(LauncherText.Get("Launcher_027"));

            _startedAt = DateTime.UtcNow;
            WriteLog(LauncherText.Get("Launcher_028") + _process.Id + "。");
            _timer.Start();
        }
        catch (Exception ex)
        {
            WriteLog(LauncherText.Get("Launcher_029") + ex);
            MessageBox.Show(
                LauncherText.Get("Launcher_030") + ex.Message + LauncherText.Get("Launcher_031") + _logPath,
                LauncherText.Get("Launcher_032"),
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
                WriteLog(LauncherText.Get("Launcher_033"));
                Close();
                return;
            }

            _process.Refresh();
            if (_process.HasExited)
            {
                int exitCode = _process.ExitCode;
                _timer.Stop();
                WriteLog(LauncherText.Get("Launcher_034") + exitCode + LauncherText.Get("Launcher_035") +
                    (DateTime.UtcNow - _startedAt).TotalMilliseconds.ToString("0") + " ms。");
                MessageBox.Show(
                    LauncherText.Get("Launcher_036") + _logPath +
                    LauncherText.Get("Launcher_037") + exitCode,
                    LauncherText.Get("Launcher_032"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                Close();
                return;
            }

            IntPtr mainWindow = _process.MainWindowHandle;
            if (mainWindow != IntPtr.Zero)
            {
                _timer.Stop();
                WriteLog(LauncherText.Get("Launcher_038") + mainWindow + LauncherText.Get("Launcher_039") +
                    (DateTime.UtcNow - _startedAt).TotalMilliseconds.ToString("0") + " ms。");

                // Keep the splash visible for at least two seconds in total.
                // If startup already took longer, close it immediately.
                TimeSpan remaining = TimeSpan.FromSeconds(2) - (DateTime.UtcNow - _splashShownAt);
                if (remaining > TimeSpan.Zero)
                {
                    WriteLog(LauncherText.Get("Launcher_040") +
                        remaining.TotalMilliseconds.ToString("0") + " ms。");
                    await System.Threading.Tasks.Task.Delay(remaining);
                }
                WriteLog(LauncherText.Get("Launcher_041") + (DateTime.UtcNow - _splashShownAt).TotalMilliseconds.ToString("0") + " ms。");
                Close();
                return;
            }

            if (DateTime.UtcNow - _startedAt > TimeSpan.FromSeconds(45))
            {
                _timer.Stop();
                WriteLog(LauncherText.Get("Launcher_042"));
                MessageBox.Show(
                    LauncherText.Get("Launcher_043") + _logPath,
                    LauncherText.Get("Launcher_044"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                Close();
            }
        }
        catch (Exception ex)
        {
            _timer.Stop();
            WriteLog(LauncherText.Get("Launcher_045") + ex);
            MessageBox.Show(LauncherText.Get("Launcher_046") + ex.Message + LauncherText.Get("Launcher_031") + _logPath,
                LauncherText.Get("Launcher_032"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
        }
    }
}



internal static class LauncherText
{
    private const uint LCMAP_TRADITIONAL_CHINESE = 0x04000000;
    private static readonly Dictionary<string, string> Simplified = Load("GameMetadataManager.Strings.resx");
    private static readonly Dictionary<string, string> Traditional = Load("GameMetadataManager.Strings.zh-TW.resx");
    private static readonly Dictionary<string, string> English = Load("GameMetadataManager.Strings.en.resx");

    private static Dictionary<string, string> Load(string resourceName)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
        {
            if (stream == null) return result;
            var document = new XmlDocument();
            document.Load(stream);
            var nodes = document.SelectNodes("/root/data");
            if (nodes == null) return result;
            foreach (XmlNode node in nodes)
            {
                var name = node.Attributes == null ? null : node.Attributes["name"];
                var value = node.SelectSingleNode("value");
                if (name != null && value != null) result[name.Value] = value.InnerText;
            }
        }
        return result;
    }

    public static string Get(string key)
    {
        var culture = CultureInfo.CurrentUICulture.Name;
        string value;
        if (culture.StartsWith("en", StringComparison.OrdinalIgnoreCase))
            return English.TryGetValue(key, out value) ? value : key;
        if (culture.Equals("zh-TW", StringComparison.OrdinalIgnoreCase) ||
            culture.Equals("zh-HK", StringComparison.OrdinalIgnoreCase) ||
            culture.Equals("zh-MO", StringComparison.OrdinalIgnoreCase))
        {
            if (!Traditional.TryGetValue(key, out value))
                value = Simplified.TryGetValue(key, out value) ? value : key;
            return ToTraditionalChinese(value);
        }
        return Simplified.TryGetValue(key, out value) ? value : key;
    }

    public static string Format(string key, params object[] args)
    {
        return String.Format(CultureInfo.CurrentUICulture, Get(key), args);
    }

    private static string ToTraditionalChinese(string value)
    {
        if (String.IsNullOrEmpty(value)) return value ?? String.Empty;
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
        return value;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int LCMapStringEx(
        string lpLocaleName, uint dwMapFlags, string lpSrcStr, int cchSrc,
        StringBuilder lpDestStr, int cchDest, IntPtr lpVersionInformation,
        IntPtr lpReserved, IntPtr sortHandle);
}
