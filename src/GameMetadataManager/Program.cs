using GameMetadataManager.Services;

namespace GameMetadataManager;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => ReportFatalError(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex) ReportFatalError(ex);
        };

        try
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm());
        }
        catch (Exception ex)
        {
            ReportFatalError(ex);
        }
    }

    private static void ReportFatalError(Exception exception)
    {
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
        MessageBox.Show(message, "游戏资料管理器 - 启动错误",
            MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
