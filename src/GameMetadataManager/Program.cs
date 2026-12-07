using System.Globalization;
using GameMetadataManager.Services;

namespace GameMetadataManager;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        WriteStartupTrace("主程序入口已执行。");
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => ReportFatalError(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex) ReportFatalError(ex);
        };

        try
        {
            var savedSettings = new SettingsStore().LoadAsync().GetAwaiter().GetResult();
            var uiCulture = new CultureInfo(savedSettings.UiLanguage switch { "zh-TW" => "zh-TW", "en" => "en", _ => "zh-CN" });
            CultureInfo.DefaultThreadCurrentUICulture = uiCulture;
            CultureInfo.CurrentUICulture = uiCulture;
            Thread.CurrentThread.CurrentUICulture = uiCulture;
            WriteStartupTrace("UI language: " + uiCulture.Name);
            WriteStartupTrace("正在初始化 WinForms。");
            ApplicationConfiguration.Initialize();
            WriteStartupTrace("WinForms 初始化完成，正在创建主窗口。");
            Application.Run(new MainForm());
            WriteStartupTrace("主窗口消息循环已正常结束。");
        }
        catch (Exception ex)
        {
            ReportFatalError(ex);
        }
    }

    internal static void WriteStartupTrace(string message)
    {
        try
        {
            var folder = Path.Combine(AppPaths.ConfDirectory, "Logs");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, $"startup-{DateTime.Now:yyyyMMdd}.log");
            File.AppendAllText(path, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [主程序] {message}{Environment.NewLine}");
        }
        catch
        {
            try
            {
                var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GameMetadataManager", "Logs");
                Directory.CreateDirectory(folder);
                var path = Path.Combine(folder, $"startup-{DateTime.Now:yyyyMMdd}.log");
                File.AppendAllText(path, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [主程序] {message}{Environment.NewLine}");
            }
            catch { }
        }
    }

    internal static void ReportFatalError(Exception exception)
    {
        WriteStartupTrace("捕获到启动异常：" + exception);

        string? logPath = null;
        try
        {
            var folder = Path.Combine(AppPaths.ConfDirectory, "Logs");
            Directory.CreateDirectory(folder);
            logPath = Path.Combine(folder, $"startup-{DateTime.Now:yyyyMMdd}.log");
            File.AppendAllText(logPath,
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] 主程序发生未处理异常：\r\n{exception}\r\n\r\n");
        }
        catch (Exception logException)
        {
            try
            {
                var folder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "GameMetadataManager", "Logs");
                Directory.CreateDirectory(folder);
                logPath = Path.Combine(folder, $"startup-{DateTime.Now:yyyyMMdd}.log");
                File.AppendAllText(logPath,
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] 主程序发生未处理异常：\r\n{exception}\r\n" +
                    $"写入程序目录日志失败：\r\n{logException}\r\n\r\n");
            }
            catch
            {
                // Last-resort reporting must never hide the original startup exception.
            }
        }

        var message = $"程序遇到错误，无法继续运行。\r\n\r\n{exception.Message}";
        if (!string.IsNullOrWhiteSpace(logPath))
            message += $"\r\n\r\n日志位置：{logPath}";
        else
            message += "\r\n\r\n日志文件也无法创建，请检查程序目录权限。";
        MessageBox.Show(UiText.Display(message), UiText.Display("游戏资料管理器 - 启动错误"),
            MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
