using GameMetadataManager.Domain;
using GameMetadataManager.Services;

namespace GameMetadataManager;

public sealed partial class MainForm
{
    private readonly RomNameCnStore _romNameCnStore = new();

    private async Task ApplyRomNameCnAsync()
    {
        if (_games.Count == 0)
        {
            ShowMessage(this, UiText.Get("RomNameCN_NoGames_Prompt"), UiText.Get("RomNameCN_NoGames_Title"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        // Imported gamelists can have an unrecognised XML folder name. Resolve that
        // case from the explicit UI choice, the directory choice, or a single
        // unambiguous platform already detected in the scanned ROM set.
        var selectedPlatformId = ResolvePlatformId(_localizationPlatformBox.Text);
        var directoryPlatformId = PlatformDefinition.All.Any(p =>
            p.Id.Equals(_directoryScrapePlatformId, StringComparison.OrdinalIgnoreCase))
            ? _directoryScrapePlatformId : null;
        var knownPlatforms = _games.Select(g => g.PlatformId)
            .Where(id => !string.IsNullOrWhiteSpace(id) && !id.Equals("unknown", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var inferredFolderPlatformId = InferPlatformIdFromFolderName(_currentFolder);
        var fallbackPlatformId = selectedPlatformId ?? directoryPlatformId ??
            (knownPlatforms.Length == 1 ? knownPlatforms[0] : null) ?? inferredFolderPlatformId;

        var unknownGames = _games.Where(g => string.IsNullOrWhiteSpace(g.PlatformId) ||
            g.PlatformId.Equals("unknown", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (unknownGames.Length > 0 && !string.IsNullOrWhiteSpace(fallbackPlatformId))
        {
            foreach (var game in unknownGames) game.PlatformId = fallbackPlatformId;
            Log(UiText.Format("RomNameCN_Log_AssignUnknown", unknownGames.Length, fallbackPlatformId));
        }
        else if (unknownGames.Length > 0)
        {
            ShowMessage(this,
                UiText.Format("RomNameCN_UnknownPlatform_Prompt", unknownGames.Length),
                UiText.Get("RomNameCN_UnknownPlatform_Title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _localizationPlatformBox.Focus();
            return;
        }

        SetBusy(true, UiText.Get("RomNameCN_Status_Matching"));
        try
        {
            var platformIds = _games.Select(game => game.PlatformId)
                .Where(id => !string.IsNullOrWhiteSpace(id) && !id.Equals("unknown", StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            Log(UiText.Format("RomNameCN_Log_UsingLocalTables", string.Join(", ", platformIds)));
            var result = await Task.Run(() => _romNameCnStore.ApplyLocalTables(_games));
            RefreshGameRows();
            _statusLabel.Text = UiText.Format("RomNameCN_Status_Applied", result.Applied);
            var missingDetails = result.MissingPlatforms.Count == 0
                ? UiText.Get("RomNameCN_Missing_None")
                : string.Join(", ", result.MissingPlatforms.Select(id =>
                {
                    if (id == UiText.Get("Platform_Unrecognized")) return UiText.Get("RomNameCN_Missing_UnknownPlatform");
                    var csvNames = RomNameCnStore.GetCsvFileNames(id);
                    var platform = PlatformDefinition.All.FirstOrDefault(item =>
                        item.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
                    return csvNames.Count > 0
                        ? UiText.Format("RomNameCN_Missing_WithFiles", string.Join(", ", csvNames), UiText.Normalize(platform?.DisplayName ?? id))
                        : UiText.Format("RomNameCN_Missing_NoTable", id);
                }));
            Log(UiText.Format("RomNameCN_Log_Result", result.Applied, result.TablesLoaded, result.TablesMissing, result.UnmatchedGames));
            var saveAnswer = ShowMessage(this, UiText.Format("RomNameCN_Result_Prompt", result.Applied, result.TablesLoaded, result.TablesMissing, result.UnmatchedGames, result.AmbiguousRows, missingDetails, AppPaths.RomNameCnDirectory),
                UiText.Get("RomNameCN_Result_Title"), MessageBoxButtons.YesNo,
                result.TablesMissing > 0 || result.AmbiguousRows > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information,
                MessageBoxDefaultButton.Button1);
            if (saveAnswer == DialogResult.Yes)
                await SaveLocalizationGamelistAsync();
        }
        catch (Exception ex)
        {
            _statusLabel.Text = UiText.Get("RomNameCN_Status_Failed");
            Log(UiText.Get("RomNameCN_Log_Error") + ex.Message);
            ShowMessage(this, ex.Message, UiText.Get("RomNameCN_Error_Title"),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            SetBusy(false);
        }
    }
}
