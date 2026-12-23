using GameMetadataManager.Domain;
using GameMetadataManager.Services;

namespace GameMetadataManager;

public sealed partial class MainForm
{
    private async Task AdaptEsDeDescriptionsAsync()
    {
        if (string.IsNullOrWhiteSpace(_currentGamelistPath) || !File.Exists(_currentGamelistPath))
        {
            ShowMessage(this, UiText.Get("Legacy_0078"), UiText.Get("Legacy_0079"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var answer = ShowMessage(this,
            UiText.Get("Legacy_0413") +
            UiText.Get("Legacy_0414") +
            UiText.Get("Legacy_0415") +
            UiText.Get("Legacy_0416") +
            UiText.Get("Legacy_0417") +
            _currentGamelistPath,
            UiText.Get("Legacy_0706"), MessageBoxButtons.YesNo, MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes) return;

        SetBusy(true, UiText.Get("Legacy_0123"));
        try
        {
            var result = await _xmlStore.AdaptDescriptionsForEsDeAsync(_currentGamelistPath);
            if (result.Changed > 0)
            {
                await _xmlStore.ImportAsync(_currentGamelistPath, _games, romRootPath: _romRootFolder);
                RefreshGameRows();
                Log(UiText.Format("MainForm_Message_028", result.Descriptions, result.Changed));
                _statusLabel.Text = UiText.Format("MainForm_Message_029", result.Changed);
                ShowMessage(this,
                    UiText.Format("MainForm_Message_030", result.Descriptions, result.Changed),
                    UiText.Get("Legacy_0583"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                Log(UiText.Format("MainForm_Message_031", result.Descriptions));
                _statusLabel.Text = UiText.Get("Legacy_0584");
                ShowMessage(this, UiText.Format("MainForm_Message_032", result.Descriptions),
                    UiText.Get("Legacy_0585"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        catch (Exception ex)
        {
            Log(UiText.Get("ESDE_DescriptionCompatibilityFailedPrefix") + ex);
            ShowMessage(this, ex.Message, UiText.Get("Legacy_0586"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            SetBusy(false);
        }
    }


    private async Task RestoreEsDeDescriptionsAsync()
    {
        if (string.IsNullOrWhiteSpace(_currentGamelistPath) || !File.Exists(_currentGamelistPath))
        {
            ShowMessage(this, UiText.Get("Legacy_0078"), UiText.Get("Legacy_0079"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var answer = ShowMessage(this,
            UiText.Get("Legacy_0418") +
            UiText.Get("Legacy_0419") + _currentGamelistPath,
            UiText.Get("Legacy_0122"), MessageBoxButtons.YesNo, MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2);
        if (answer != DialogResult.Yes) return;

        SetBusy(true, UiText.Get("Legacy_0124"));
        try
        {
            var result = await _xmlStore.RestoreDescriptionsForEsDeAsync(_currentGamelistPath);
            if (result.Changed > 0)
            {
                await _xmlStore.ImportAsync(_currentGamelistPath, _games, romRootPath: _romRootFolder);
                RefreshGameRows();
                Log(UiText.Format("MainForm_Message_033", result.Descriptions, result.Changed));
                _statusLabel.Text = UiText.Format("MainForm_Message_034", result.Changed);
                ShowMessage(this,
                    UiText.Format("MainForm_Message_035", result.Descriptions, result.Changed),
                    UiText.Get("Legacy_0587"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                Log(UiText.Format("MainForm_Message_036", result.Descriptions));
                _statusLabel.Text = UiText.Get("Legacy_0588");
                ShowMessage(this, UiText.Format("MainForm_Message_037", result.Descriptions),
                    UiText.Get("Legacy_0589"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        catch (Exception ex)
        {
            Log(UiText.Get("ESDE_DescriptionRestoreFailedPrefix") + ex);
            ShowMessage(this, ex.Message, UiText.Get("Legacy_0590"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            SetBusy(false);
        }
    }
}
