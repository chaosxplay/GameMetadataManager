using System.Globalization;
using System.Resources;

namespace GameMetadataManager;

internal static class UiText
{
    private static readonly ResourceManager Resources =
        new("GameMetadataManager.Strings", typeof(UiText).Assembly);

    public static string Get(string key) =>
        Resources.GetString(key, CultureInfo.CurrentUICulture) ?? key;
}
