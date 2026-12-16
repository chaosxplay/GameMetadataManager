using System.Globalization;
using System.Text.Json;
using GameMetadataManager.Services;

namespace GameMetadataManager;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        WriteStartupTrace(UiText.Get("Startup_Entry"));
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => ReportFatalError(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex) ReportFatalError(ex);
        };

        try
        {
            var settingsStore = new SettingsStore();
            var savedSettings = settingsStore.LoadAsync().GetAwaiter().GetResult();
            var configuredLanguage = ReadConfiguredUiLanguage(AppPaths.SettingsFilePath);
            if (configuredLanguage is null)
            {
                savedSettings.UiLanguage = DetectSystemUiLanguage();
                settingsStore.SaveAsync(savedSettings).GetAwaiter().GetResult();
                WriteStartupTrace(UiText.Format("Startup_FirstRunLanguage", savedSettings.UiLanguage));
            }
            else
            {
                savedSettings.UiLanguage = configuredLanguage;
                WriteStartupTrace(UiText.Format("Startup_ConfiguredLanguage", configuredLanguage));
            }

            var uiCulture = new CultureInfo(savedSettings.UiLanguage switch { "zh-TW" => "zh-TW", "en" => "en", _ => "zh-CN" });
            CultureInfo.DefaultThreadCurrentUICulture = uiCulture;
            CultureInfo.CurrentUICulture = uiCulture;
            Thread.CurrentThread.CurrentUICulture = uiCulture;
            WriteStartupTrace("UI language: " + uiCulture.Name);
            WriteStartupTrace(UiText.Get("Startup_InitializeWinForms"));
            ApplicationConfiguration.Initialize();
            WriteStartupTrace(UiText.Get("Startup_WinFormsInitialized"));
            Application.Run(new MainForm());
            WriteStartupTrace(UiText.Get("Startup_MessageLoopEnded"));
        }
        catch (Exception ex)
        {
            ReportFatalError(ex);
        }
    }


    private static string? ReadConfiguredUiLanguage(string settingsPath)
    {
        if (!File.Exists(settingsPath)) return null;

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(settingsPath));
            if (!document.RootElement.TryGetProperty("UiLanguage", out var languageElement) ||
                languageElement.ValueKind != JsonValueKind.String)
                return null;

            return languageElement.GetString() switch
            {
                "zh-CN" => "zh-CN",
                "zh-TW" => "zh-TW",
                "en" => "en",
                _ => null
            };
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            WriteStartupTrace(UiText.Format("Startup_ReadLanguageFailed", ex.Message));
            return null;
        }
    }

    private static string DetectSystemUiLanguage()
    {
        static string? MapCulture(CultureInfo culture)
        {
            var name = culture.Name;
            if (name.StartsWith("zh-TW", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("zh-HK", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("zh-MO", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("Hant", StringComparison.OrdinalIgnoreCase))
                return "zh-TW";

            if (name.StartsWith("zh-CN", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("zh-SG", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("Hans", StringComparison.OrdinalIgnoreCase))
                return "zh-CN";

            if (culture.TwoLetterISOLanguageName.Equals("zh", StringComparison.OrdinalIgnoreCase))
                return "zh-CN";

            return null;
        }

        var currentUiLanguage = MapCulture(CultureInfo.CurrentUICulture);
        if (currentUiLanguage is not null) return currentUiLanguage;

        var installedUiLanguage = MapCulture(CultureInfo.InstalledUICulture);
        return installedUiLanguage ?? "en";
    }

    internal static void WriteStartupTrace(string message)
    {
        try
        {
            var folder = Path.Combine(AppPaths.ConfDirectory, "Logs");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, $"startup-{DateTime.Now:yyyyMMdd}.log");
            File.AppendAllText(path, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{UiText.Get("Startup_MainTag")}] {message}{Environment.NewLine}");
        }
        catch
        {
            try
            {
                var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GameMetadataManager", "Logs");
                Directory.CreateDirectory(folder);
                var path = Path.Combine(folder, $"startup-{DateTime.Now:yyyyMMdd}.log");
                File.AppendAllText(path, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{UiText.Get("Startup_MainTag")}] {message}{Environment.NewLine}");
            }
            catch { }
        }
    }

    internal static void ReportFatalError(Exception exception)
    {
        WriteStartupTrace(UiText.Format("Startup_UnhandledException", exception));

        string? logPath = null;
        try
        {
            var folder = Path.Combine(AppPaths.ConfDirectory, "Logs");
            Directory.CreateDirectory(folder);
            logPath = Path.Combine(folder, $"startup-{DateTime.Now:yyyyMMdd}.log");
            File.AppendAllText(logPath,
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {UiText.Format("Startup_MainUnhandledException", exception)}");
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
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {UiText.Format("Startup_MainUnhandledException", exception)}" +
                    UiText.Format("Startup_LogWriteFailed", logException));
            }
            catch
            {
                // Last-resort reporting must never hide the original startup exception.
            }
        }

        var message = UiText.Format("Startup_FatalMessage", exception.Message);
        if (!string.IsNullOrWhiteSpace(logPath))
            message += UiText.Format("Startup_LogPath", logPath);
        else
            message += UiText.Get("Startup_LogUnavailable");
        MessageBox.Show(message, UiText.Get("Startup_FatalCaption"),
            MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
