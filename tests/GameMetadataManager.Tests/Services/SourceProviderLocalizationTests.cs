using System.Xml.Linq;
using Xunit;

namespace GameMetadataManager.Tests.Services;

public sealed class SourceProviderLocalizationTests
{
    private static readonly string[] ResourceFiles =
    [
        "Strings.resx",
        "Strings.en.resx",
        "Strings.zh-TW.resx"
    ];

    [Fact]
    public void EveryProviderAndCategoryResourceKeyExistsInAllSupportedLanguages()
    {
        var expectedKeys = SourceProviderCatalog.All
            .SelectMany(source => new[] { source.Description, source.UnavailableReason }
                .Where(key => !string.IsNullOrWhiteSpace(key))
                .Concat(source.Categories.Select(category => category.Label)))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var resourceDirectory = FindResourceDirectory();

        foreach (var fileName in ResourceFiles)
        {
            var path = Path.Combine(resourceDirectory, fileName);
            var document = XDocument.Load(path);
            var entries = document.Root!
                .Elements("data")
                .ToArray();

            var duplicateKeys = entries
                .Select(entry => (string?)entry.Attribute("name"))
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .GroupBy(name => name!, StringComparer.Ordinal)
                .Where(group => group.Count() > 1)
                .Select(group => group.Key)
                .ToArray();

            Assert.Empty(duplicateKeys);

            var values = entries.ToDictionary(
                entry => (string)entry.Attribute("name")!,
                entry => entry.Element("value")?.Value ?? string.Empty,
                StringComparer.Ordinal);

            foreach (var key in expectedKeys)
            {
                Assert.True(values.TryGetValue(key, out var value),
                    $"{fileName} is missing resource key '{key}'.");
                Assert.False(string.IsNullOrWhiteSpace(value),
                    $"{fileName} has an empty value for resource key '{key}'.");
            }
        }
    }

    private static string FindResourceDirectory()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "src", "GameMetadataManager");
            if (File.Exists(Path.Combine(candidate, "Strings.resx")))
                return candidate;
        }

        throw new DirectoryNotFoundException(
            "Could not locate src/GameMetadataManager/Strings.resx from the test output directory.");
    }
}
