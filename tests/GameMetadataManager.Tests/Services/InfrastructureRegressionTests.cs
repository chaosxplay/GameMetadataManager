using Xunit;
using System.Security.Cryptography;
using System.Text;
using GameMetadataManager.Services;

namespace GameMetadataManager.Tests.Services;

public sealed class CredentialProtectionTests
{
    [Fact]
    public void ProtectAndUnprotect_RoundTripsCredentialBytes()
    {
        var plaintext = Encoding.UTF8.GetBytes("GMM-test-api-key-敏感凭据-12345");

        var protectedBytes = CredentialProtection.Protect(plaintext);

        Assert.NotEmpty(protectedBytes);
        Assert.NotEqual(plaintext, protectedBytes);
        Assert.Equal(plaintext, CredentialProtection.Unprotect(protectedBytes));
    }

    [Fact]
    public void Unprotect_ThrowsForInvalidProtectedPayload()
    {
        var invalidPayload = Enumerable.Repeat((byte)0xA5, 32).ToArray();

        Assert.Throws<CryptographicException>(() =>
            CredentialProtection.Unprotect(invalidPayload));
    }
}

public sealed class MameMachineIndexTests
{
    [Fact]
    public void EmbeddedIndex_LoadsExpectedReleaseAndCompleteMachineCatalogue()
    {
        Assert.Equal("0.289", MameMachineIndex.Version);
        Assert.True(MameMachineIndex.Count >= 40_000);
    }

    [Fact]
    public void TryResolveTitle_UsesRomBasenameAndIgnoresShortNameCase()
    {
        Assert.True(MameMachineIndex.TryResolveTitle(
            @"D:\Arcade\ROMs\PACMAN.ZIP", out var title));

        Assert.False(string.IsNullOrWhiteSpace(title));
    }

    [Fact]
    public void TryGetMachine_ExposesCloneAndParentMetadataForKnownSet()
    {
        Assert.True(MameMachineIndex.TryGetMachine("pacman.zip", out var machine));
        Assert.NotNull(machine);
        Assert.Equal("pacman", machine.Name, ignoreCase: true);
        Assert.False(string.IsNullOrWhiteSpace(machine.Description));

        var candidates = MameMachineIndex.GetSearchTitleCandidates("pacman.zip");
        Assert.NotEmpty(candidates);
        Assert.Equal(machine.Description, candidates[0]);

        if (!string.IsNullOrWhiteSpace(machine.CloneOf))
        {
            var parentCandidates = MameMachineIndex.GetSearchTitleCandidates(machine.CloneOf);
            Assert.NotEmpty(parentCandidates);
            Assert.Contains(parentCandidates[0], candidates);
        }

        Assert.Equal(candidates.Count,
            candidates.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("gmm-unknown-machine-name.zip")]
    public void TryResolveTitle_ReturnsFalseForEmptyOrUnknownNames(string? romFileName)
    {
        Assert.False(MameMachineIndex.TryResolveTitle(romFileName, out var title));
        Assert.Equal("", title);
    }

    [Fact]
    public void GetSearchTitleCandidates_ReturnsEmptyForUnknownMachine()
    {
        Assert.Empty(MameMachineIndex.GetSearchTitleCandidates("gmm-unknown-machine-name.zip"));
    }
}
