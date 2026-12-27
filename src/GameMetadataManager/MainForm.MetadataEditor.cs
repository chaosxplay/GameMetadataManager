using GameMetadataManager.Domain;
using GameMetadataManager.Services;

namespace GameMetadataManager;

public sealed partial class MainForm
{
    private void BuildMetadataEditor()
    {
        var fields = new (string Label, string Property, bool Multiline, int Height)[]
        {
            (UiText.Get("Legacy_0534"), nameof(GameMetadata.Name), true, 54),
            (UiText.Get("Legacy_0613"), nameof(GameMetadata.Description), true, 232),
            (UiText.Get("Legacy_0614"), nameof(GameMetadata.Developer), false, 46),
            (UiText.Get("Legacy_0615"), nameof(GameMetadata.Publisher), false, 46),
            (UiText.Get("Legacy_0616"), nameof(GameMetadata.ReleaseDate), false, 46),
            (UiText.Get("Legacy_0617"), nameof(GameMetadata.Genre), false, 46),
            (UiText.Get("Legacy_0728"), nameof(GameMetadata.RatingStars), false, 46),
        };
        var editor = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, RowCount = fields.Length, Padding = new Padding(10, 8, 12, 8), BackColor = Color.White };
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 172));
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var i = 0; i < fields.Length; i++)
        {
            var field = fields[i];
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, field.Height));
            var fieldLabel = new Label { Text = field.Label, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Regular), ForeColor = Color.FromArgb(51, 65, 85), Padding = new Padding(2, 0, 4, 0) };
            _metadataLabels[field.Property] = fieldLabel;
            editor.Controls.Add(fieldLabel, 0, i);
            var input = new TextBox { Dock = DockStyle.Fill, Multiline = field.Multiline, WordWrap = true, AcceptsReturn = field.Multiline, ScrollBars = field.Property == nameof(GameMetadata.Description) ? ScrollBars.Vertical : ScrollBars.None, Font = new Font("Microsoft YaHei UI", 11F), Margin = field.Property == nameof(GameMetadata.Name) ? new Padding(3, 2, 3, 2) : new Padding(3, 5, 3, 5), BorderStyle = BorderStyle.FixedSingle };
            input.TextChanged += (_, _) =>
            {
                if (_updatingMetadataEditor || _displayedMetadataGame is null) return;
                WriteMetadataValue(_displayedMetadataGame, field.Property, input.Text);
                var original = _originalMetadataValues.TryGetValue(_displayedMetadataGame.Id, out var values) && values.TryGetValue(field.Property, out var initial) ? initial : "";
                input.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Regular);
                _metadataLabels[field.Property].ForeColor = string.Equals(input.Text, original, StringComparison.Ordinal) ? Color.FromArgb(51, 65, 85) : Color.Firebrick;
                _statusLabel.Text = UiText.Get("Legacy_0429");
            };
            _metadataInputs[field.Property] = input;
            if (field.Property == nameof(GameMetadata.Name))
            {
                var nameRow = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1,
                    Margin = new Padding(3, 2, 3, 2), Padding = Padding.Empty
                };
                nameRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                nameRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 136));
                nameRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                var searchButton = CreateActionButton(UiText.Get("Legacy_0618"), async () =>
                {
                    var query = input.Text.Trim();
                    if (string.IsNullOrWhiteSpace(query))
                    {
                        ShowMessage(this, UiText.Get("Legacy_0430"), UiText.Get("Legacy_0619"),
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                        input.Focus();
                        return;
                    }
                    var languageNameSuffix = _translationLanguageBox.SelectedIndex switch
                    {
                        1 => UiText.Get("Legacy_0431"),
                        2 => "English name",
                        3 => UiText.Get("Legacy_0432"),
                        4 => "한국 이름",
                        5 => "nombre en español",
                        6 => "nom français",
                        7 => "deutscher Name",
                        8 => "nome em português",
                        9 => "название на русском",
                        10 => "الاسم باللغة العربية",
                        11 => "हिंदी नाम",
                        12 => "ชื่อภาษาไทย",
                        13 => "tên tiếng Việt",
                        14 => "nama bahasa Indonesia",
                        15 => "Türkçe adı",
                        16 => "nome italiano",
                        17 => "Nederlandse naam",
                        18 => "polska nazwa",
                        19 => "українська назва",
                        20 => "svenskt namn",
                        21 => "ελληνικό όνομα",
                        22 => "שם בעברית",
                        _ => UiText.Get("Legacy_0433")
                    };
                    var searchUrl = "https://cn.bing.com/search?q=" +
                        Uri.EscapeDataString(query + " " + languageNameSuffix);
                    try
                    {
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                        {
                            FileName = searchUrl,
                            UseShellExecute = true
                        });
                        Log(UiText.Get("Legacy_0499") + languageNameSuffix + "）：" + query);
                    }
                    catch (Exception ex)
                    {
                        ShowMessage(this, UiText.Get("Legacy_0620") + ex.Message, UiText.Get("Legacy_0621"),
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                    await Task.CompletedTask;
                });
                searchButton.Dock = DockStyle.Fill;
                searchButton.Margin = new Padding(6, 0, 0, 0);
                nameRow.Controls.Add(input, 0, 0);
                nameRow.Controls.Add(searchButton, 1, 0);
                editor.Controls.Add(nameRow, 1, i);
            }
            else if (field.Property == nameof(GameMetadata.Description))
            {
                var descriptionRow = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1,
                    Margin = new Padding(3, 5, 3, 5), Padding = Padding.Empty
                };
                descriptionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                descriptionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 136));
                descriptionRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                var searchButton = CreateActionButton(UiText.Get("Legacy_0618"), async () =>
                {
                    var gameName = _metadataInputs.TryGetValue(nameof(GameMetadata.Name), out var nameInput)
                        ? nameInput.Text.Trim()
                        : _displayedMetadataGame?.Name?.Trim() ?? "";
                    if (string.IsNullOrWhiteSpace(gameName))
                    {
                        ShowMessage(this, UiText.Get("Legacy_0430"), UiText.Get("Legacy_0619"),
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                        _metadataInputs[nameof(GameMetadata.Name)].Focus();
                        return;
                    }

                    var searchUrl = "https://cn.bing.com/search?q=" +
                        Uri.EscapeDataString(gameName + " wiki");
                    try
                    {
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                        {
                            FileName = searchUrl,
                            UseShellExecute = true
                        });
                        Log(UiText.Get("Legacy_0618") + " wiki：" + gameName);
                    }
                    catch (Exception ex)
                    {
                        ShowMessage(this, UiText.Get("Legacy_0620") + ex.Message, UiText.Get("Legacy_0621"),
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                    await Task.CompletedTask;
                });
                searchButton.AutoSize = false;
                searchButton.Size = new Size(130, 48);
                searchButton.Margin = new Padding(0, 2, 0, 2);
                var updateMainListButton = CreateActionButton(
                    UiText.Get("MetadataEditor_UpdateToMainList"),
                    UpdateDescriptionToMainListAsync);
                updateMainListButton.AutoSize = false;
                updateMainListButton.Size = new Size(130, 48);
                updateMainListButton.Margin = new Padding(0, 2, 0, 2);

                var descriptionActions = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    ColumnCount = 1,
                    RowCount = 3,
                    Margin = new Padding(6, 0, 0, 0),
                    Padding = Padding.Empty
                };
                descriptionActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                descriptionActions.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
                descriptionActions.RowStyles.Add(new RowStyle(SizeType.Absolute, 104));
                descriptionActions.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

                var centeredButtons = new FlowLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    FlowDirection = FlowDirection.TopDown,
                    WrapContents = false,
                    AutoSize = false,
                    Margin = Padding.Empty,
                    Padding = Padding.Empty
                };
                centeredButtons.Controls.Add(searchButton);
                centeredButtons.Controls.Add(updateMainListButton);
                descriptionActions.Controls.Add(centeredButtons, 0, 1);
                descriptionRow.Controls.Add(input, 0, 0);
                descriptionRow.Controls.Add(descriptionActions, 1, 0);
                editor.Controls.Add(descriptionRow, 1, i);
            }
            else if (field.Property is nameof(GameMetadata.Developer)
                or nameof(GameMetadata.Publisher)
                or nameof(GameMetadata.ReleaseDate)
                or nameof(GameMetadata.Genre)
                or nameof(GameMetadata.RatingStars))
            {
                // Keep these single-line editors aligned with the Name editor:
                // reserve the same right-side action column so both edges match.
                var alignedRow = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1,
                    Margin = new Padding(3, 5, 3, 5), Padding = Padding.Empty
                };
                alignedRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                alignedRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 136));
                alignedRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                alignedRow.Controls.Add(input, 0, 0);
                editor.Controls.Add(alignedRow, 1, i);
            }
            else
            {
                editor.Controls.Add(input, 1, i);
            }
        }
        _metadataEditor.Controls.Add(editor);
    }
    
    private async Task UpdateDescriptionToMainListAsync()
    {
        var game = _displayedMetadataGame;
        if (game is null) return;

        try
        {
            var platformFolder = GetGameDataFolderName(GetScrapePlatformId(game));
            var mainGamelistPath = Path.Combine(
                AppPaths.GetPlatformDirectory(platformFolder), "gamelist.xml");
            var updated = await _xmlStore.UpdateDescriptionAsync(
                mainGamelistPath, game, _romRootFolder);
            await RefreshMainMetadataWarningsAsync(GetScrapePlatformId(game));
            var message = UiText.Get(updated
                ? "MetadataEditor_UpdateToMainList_Success"
                : "MetadataEditor_UpdateToMainList_AlreadyCurrent");
            Log(message + " " + mainGamelistPath);
            _statusLabel.Text = message;
            ShowMessage(this, message, UiText.Get("MetadataEditor_UpdateToMainList_Title"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            var title = UiText.Get("MetadataEditor_UpdateToMainList_Failed");
            Log(title + ": " + ex.Message);
            ShowMessage(this, ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ShowSelectedGame()
    {
        if (_gamesList.SelectedItems.Count == 0 || _gamesList.SelectedItems[0].Tag is not GameMetadata game)
        {
            StopActiveVideoPlayback();
            _displayedMetadataGame = null;
            _metadataEditor.Visible = false;
            return;
        }
        if (!ReferenceEquals(_displayedMetadataGame, game)) StopActiveVideoPlayback();
        _displayedMetadataGame = game;
        if (!_originalMetadataValues.TryGetValue(game.Id, out var originalValues))
        {
            originalValues = _metadataInputs.Keys.ToDictionary(property => property, property => ReadMetadataValue(game, property), StringComparer.Ordinal);
            _originalMetadataValues[game.Id] = originalValues;
        }
        _updatingMetadataEditor = true;
        _metadataEditor.SuspendLayout();
        try
        {
            foreach (var pair in _metadataInputs)
            {
                var value = ReadMetadataValue(game, pair.Key);
                if (!string.Equals(pair.Value.Text, value, StringComparison.Ordinal)) pair.Value.Text = value;
                var original = originalValues.TryGetValue(pair.Key, out var initial) ? initial : "";
                pair.Value.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Regular);
                _metadataLabels[pair.Key].ForeColor = string.Equals(value, original, StringComparison.Ordinal) ? Color.FromArgb(51, 65, 85) : Color.Firebrick;
            }
            _metadataEditor.Visible = true;
        }
        finally { _metadataEditor.ResumeLayout(true); _updatingMetadataEditor = false; }
    }
    private static string ReadMetadataValue(GameMetadata game, string property) => property switch
    {
        nameof(GameMetadata.Name) => game.Name,
        nameof(GameMetadata.Description) => game.Description,
        nameof(GameMetadata.Developer) => game.Developer,
        nameof(GameMetadata.Publisher) => game.Publisher,
        nameof(GameMetadata.ReleaseDate) => game.ReleaseDate,
        nameof(GameMetadata.Genre) => game.Genre,
        nameof(GameMetadata.Players) => game.Players,
        nameof(GameMetadata.RatingStars) => game.RatingStars.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture),
        _ => ""
    };

    private static void WriteMetadataValue(GameMetadata game, string property, string value)
    {
        switch (property)
        {
            case nameof(GameMetadata.Name): game.Name = value; break;
            case nameof(GameMetadata.Description): game.Description = value; break;
            case nameof(GameMetadata.Developer): game.Developer = value; break;
            case nameof(GameMetadata.Publisher): game.Publisher = value; break;
            case nameof(GameMetadata.ReleaseDate): game.ReleaseDate = value; break;
            case nameof(GameMetadata.Genre): game.Genre = value; break;
            case nameof(GameMetadata.Players): game.Players = value; break;
            case nameof(GameMetadata.RatingStars):
                if (double.TryParse(value, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var stars))
                    game.RatingStars = stars;
                break;
        }
    }
}
