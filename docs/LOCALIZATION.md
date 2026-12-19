# GMM localization workflow

GMM uses .NET `.resx` resource files as the source of truth for all new user-facing text.

## Resource files

- `Strings.resx`: source language (Simplified Chinese).
- `Strings.en.resx`: English. It must contain exactly the same keys as the source file.
- `Strings.zh-TW.resx`: Traditional Chinese (Taiwan). Every semantic key must have an explicit Traditional Chinese translation. Only `Legacy_####` compatibility entries may fall back to the Simplified Chinese source and be converted to Traditional Chinese at runtime.
- Add `Strings.<culture>.resx` for any future language. New languages must contain every source key before the build can pass.

Resource keys are semantic identifiers, not translated sentences. Prefer names such as `Dialog_ScrapeCompleted`, `Prompt_SaveGamelist`, and `Button_Cancel`.

## Adding or changing text

1. Add a stable key and its Simplified Chinese value to `Strings.resx`.
2. Add the same key and a reviewed English translation to `Strings.en.resx`.
3. Add a reviewed Traditional Chinese value to `Strings.zh-TW.resx`. Every semantic key must be present; CI fails if one is missing. Legacy compatibility entries may temporarily use runtime conversion.
4. In C#, retrieve the text by key:

```csharp
var prompt = UiText.Get("Prompt_SaveGamelist");
var result = UiText.Format("Dialog_ScrapeCompleted", gameCount);
```

Use numbered .NET format placeholders (`{0}`, `{1}`) for dynamic values. Keep file paths, game titles, provider names, HTTP codes, and exception details as format arguments rather than translating or rewriting them.

Do not add new Chinese-to-English phrase replacements to `UiText.cs`. Do not use `UiText.Display` for new code; it remains only as a compatibility bridge for older call sites that have not yet been migrated to semantic resource keys.

## Legacy compatibility

The existing phrase-based translations were migrated into the resource files as `Legacy_####` entries. `Localization/legacy-map.json` maps their original Simplified Chinese fragments to those resource keys. This keeps older code working while the application is migrated gradually.

Do not renumber or manually edit `Legacy_####` keys. New strings must use semantic keys. When an old call site is migrated to `UiText.Get` or `UiText.Format`, its legacy mapping can be removed in a separate cleanup after confirming no remaining call site depends on it.

## Build-time enforcement

`scripts/Validate-Localization.ps1` runs in every Windows build before compilation. It checks:

- valid XML and unique, non-empty resource entries;
- exact source/English key parity;
- missing or unknown keys in other language resources;
- every legacy-map entry points to the matching source and English resource;
- every literal `UiText.Get` / `UiText.Format` call references an existing key;\n- every `UiText.Format` resource uses the same numbered placeholders in Simplified Chinese, English, and Traditional Chinese.

A missing English translation fails CI, so a feature cannot be merged and released with an untranslated English resource. Traditional Chinese must include every semantic key. Only legacy compatibility strings may use automatic conversion, and CI reports their count.

No online translation service, API key, paid service, or network request is used during localization validation or the build.


## Platform selector categories

The Game Scraping platform selector groups systems into eight families. Every visible category label must have a semantic resource key in Simplified Chinese, Traditional Chinese, and English. New ES-DE systems remain visible even when no explicit family mapping exists; unclassified systems are assigned to the default family. Category grouping must not alter platform canonical IDs or provider mappings.

## Preventing untranslated UI text

The Windows Build workflow also scans all application C# source files (UI, services, domain models, provider catalog, and startup code) for Chinese string literals. Every user-facing literal must be covered by the legacy compatibility map (or be implemented with a semantic `UiText.Get/Format` resource key). The culture-specific main window title is intentionally exempt because it is assembled separately. This catches missing translations during CI rather than after a user reports them.

Do not add new visible Chinese strings directly to controls, status messages, or dialogs. Add a semantic resource key to all supported languages for new code; the legacy map is retained only while older phrase-based code is being migrated.


The standalone native launcher is compiled separately from the main WinForms application. Its startup diagnostics and error dialogs use the small `LauncherText` catalog in `src/Launcher/Launcher.cs`; add both Simplified Chinese source phrases and English translations there when changing launcher messages. Traditional Chinese is converted using the Windows language mapping. CI checks that every Chinese launcher string is covered by that catalog.
