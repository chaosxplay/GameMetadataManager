# ScreenScraper Live Media Validation

This is an optional integration check for the ScreenScraper media catalogue and real game assets. It is deliberately separate from the normal offline automated test suite.

## Run from GitHub Actions

1. Open **Actions → ScreenScraper Live Media Validation**.
2. Select **Run workflow**.
3. Keep the default sample or enter another GMM platform ID and game title.
4. After the run completes, download the `gmm-screenscraper-live-media-validation` artifact.

The workflow uses the repository Actions secrets already required by the Windows publish workflow:

- `GMM_SCREENSCRAPER_DEVELOPER_ID`
- `GMM_SCREENSCRAPER_DEVELOPER_PASSWORD`

A ScreenScraper member account is not required. Credentials are passed only as environment variables and are not written to the report or artifact.

Default sample:

- Platform: `gba`
- Game: `Advance Wars 2 - Black Hole Rising`

## What the validation checks

- Reads the live `mediasJeuListe.php` catalogue.
- Resolves the GMM platform to its numeric ScreenScraper system ID.
- Searches the representative game and fetches its full details by the selected ScreenScraper game ID.
- Compares the live catalogue and the sample game's available assets with the 14 media types currently approved by GMM.
- Downloads every approved media type available for the sample game.
- Verifies that files are non-empty, use the ROM/game basename without category suffixes, and are stored in the expected main-media or `Extras/ScreenScraper/` directory.
- Requires a real cover (`box-2D`) and video (`video`) download for the default sample.

The report lists approved types that are absent from the global catalogue or the representative game. Other ScreenScraper API types are reported for reference only; this workflow does not add them to GMM automatically.

## Approved ScreenScraper media mapping

| GMM key | ScreenScraper API type | Directory relative to `GameData/<platform>/` |
| --- | --- | --- |
| `image` | `box-2D` | `covers/` |
| `box3d` | `box-3D` | `3dboxes/` |
| `screenshot` | `ss` | `screenshots/` |
| `titlescreen` | `sstitle` | `titlescreens/` |
| `fanart` | `fanart` | `fanart/` |
| `wheel` | `wheel` | `marquees/` |
| `wheel-carbon` | `wheel-carbon` | `Extras/ScreenScraper/wheel-carbon/` |
| `wheel-steel` | `wheel-steel` | `Extras/ScreenScraper/wheel-steel/` |
| `steamgrid` | `steamgrid` | `Extras/ScreenScraper/steamgrid/` |
| `bezel-16-9` | `bezel-16-9` | `Extras/ScreenScraper/bezel/` |
| `video` | `video` | `videos/` |
| `manual` | `manuel` | `manuals/` |
| `physicalmedia` | `support-2D` | `physicalmedia/` |
| `support-texture` | `support-texture` | `Extras/ScreenScraper/support-texture/` |

## Local execution

Set the two developer credential environment variables, then run:

```powershell
$env:GMM_SCREENSCRAPER_LIVE_PLATFORM_ID = "gba"
$env:GMM_SCREENSCRAPER_LIVE_GAME_TITLE = "Advance Wars 2 - Black Hole Rising"
$env:GMM_SCREENSCRAPER_LIVE_OUTPUT = "$PWD/TestResults/ScreenScraperLiveMedia"

dotnet test tests/GameMetadataManager.Tests/GameMetadataManager.Tests.csproj `
  --configuration Release `
  --filter "FullyQualifiedName~ScreenScraperLiveMediaValidationTests"
```

The live test is skipped (without network access) when developer credentials are not provided. The normal Windows Build workflow remains an offline test/build workflow.

## Recorded live validation

The first live run completed successfully on 2026-12-27:

- [GitHub Actions run #1](https://github.com/chaosxplay/GameMetadataManager/actions/runs/52074325841)
- Platform: `gba` (ScreenScraper system ID `12`)
- Selected game: `Advance Wars 2 : Black Hole Rising` (game ID `3773`)
- The live catalogue contained 50 media types. All 14 GMM-approved types were present in the catalogue.
- The sample game provided 13 of the 14 approved types; all 13 available assets downloaded successfully and were verified as non-empty files in their expected directories.
- The sample did not provide a `bezel-16-9` asset. This is an unavailable per-game asset, not a catalogue or download failure.
- The report listed the other API media types for reference only; the approved GMM mapping was not expanded.

The run artifact is temporary and expires according to GitHub Actions artifact retention. The workflow can be run again to reproduce the live check.
