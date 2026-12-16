using System.ComponentModel;

namespace GameMetadataManager;

[AttributeUsage(AttributeTargets.All)]
internal sealed class LocalizedCategoryAttribute : CategoryAttribute
{
    public LocalizedCategoryAttribute(string resourceKey) : base(resourceKey) { }

    protected override string GetLocalizedString(string value) => UiText.Get(value);
}

[AttributeUsage(AttributeTargets.All)]
internal sealed class LocalizedDisplayNameAttribute : DisplayNameAttribute
{
    public LocalizedDisplayNameAttribute(string resourceKey) : base(resourceKey) { }

    public override string DisplayName => UiText.Get(base.DisplayName);
}

[AttributeUsage(AttributeTargets.All)]
internal sealed class LocalizedDescriptionAttribute : DescriptionAttribute
{
    public LocalizedDescriptionAttribute(string resourceKey) : base(resourceKey) { }

    public override string Description => UiText.Get(base.Description);
}
