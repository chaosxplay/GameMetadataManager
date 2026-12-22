using GameMetadataManager.Domain;

namespace GameMetadataManager.Services;

/// <summary>
/// Owns the HTTP transport and the single provider client required by an
/// external-provider scrape operation. MainForm retains orchestration and UI.
/// </summary>
public sealed class ExternalProviderClientSession : IDisposable
{
    private bool _disposed;

    public HttpClient MediaHttp { get; }
    public TheGamesDbClient? TheGamesDb { get; }
    public ArcadeDbClient? ArcadeDb { get; }
    public IgdbClient? Igdb { get; }
    public MobyGamesClient? MobyGames { get; }
    public PcStoreClient? PcStore { get; }
    public LaunchBoxClient? LaunchBox { get; }

    public ExternalProviderClientSession(string provider, AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        MediaHttp = NetworkHttpClientFactory.Create(settings, TimeSpan.FromMinutes(3));
        try
        {
            switch (provider)
            {
                case "TheGamesDB":
                    TheGamesDb = new TheGamesDbClient(settings);
                    break;
                case "ArcadeDB":
                    ArcadeDb = new ArcadeDbClient(settings);
                    break;
                case "IGDB":
                    Igdb = new IgdbClient(settings);
                    break;
                case "MobyGames":
                    MobyGames = new MobyGamesClient(settings);
                    break;
                case "GOG":
                case "Steam":
                case "SteamGridDB":
                    PcStore = new PcStoreClient(settings);
                    break;
                case "LaunchBox":
                    LaunchBox = new LaunchBoxClient(settings);
                    break;
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        LaunchBox?.Dispose();
        PcStore?.Dispose();
        MobyGames?.Dispose();
        Igdb?.Dispose();
        ArcadeDb?.Dispose();
        TheGamesDb?.Dispose();
        MediaHttp.Dispose();
    }
}
