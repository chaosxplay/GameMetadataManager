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
        try
        {
            var folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "GameMetadataManager", "Logs");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, $"startup-{DateTime.Now:yyyyMMdd}.log");
            File.AppendAllText(path,
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {exception}\r\n\r\n");
            MessageBox.Show(
                $"程序遇到错误，无法继续运行。\r\n\r\n{exception.Message}\r\n\r\n日志位置：{path}",
                "游戏资料管理器 - 启动错误",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        catch
        {
            // Last-resort reporting must never hide the original startup exception.
        }
    }
}
