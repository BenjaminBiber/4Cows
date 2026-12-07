using Meadow.Client.Components.Ui;

namespace Meadow.Data.Tests.Ui;

public class MeadowButtonClassesTests
{
    [Theory]
    [InlineData(MeadowButtonVariant.Default, MeadowButtonSize.Normal, null, false, "mw-btn")]
    [InlineData(MeadowButtonVariant.Primary, MeadowButtonSize.Wide, null, false, "mw-btn mw-btn--primary mw-btn--wide")]
    [InlineData(MeadowButtonVariant.Plain, MeadowButtonSize.Wide, null, false, "mw-btn mw-btn--plain mw-btn--wide")]
    [InlineData(MeadowButtonVariant.Ghost, MeadowButtonSize.Small, null, false, "mw-btn mw-btn--ghost mw-btn--sm")]
    [InlineData(MeadowButtonVariant.Danger, MeadowButtonSize.Small, null, false, "mw-btn mw-btn--danger mw-btn--sm")]
    [InlineData(MeadowButtonVariant.Warning, MeadowButtonSize.Block, null, false, "mw-btn mw-btn--warning mw-btn--block")]
    [InlineData(MeadowButtonVariant.Success, MeadowButtonSize.Normal, "mw-btn--spaced", false, "mw-btn mw-btn--success mw-btn--spaced")]
    [InlineData(MeadowButtonVariant.Primary, MeadowButtonSize.Normal, null, true, "mw-btn mw-btn--primary is-busy")]
    public void For_builds_the_class_list(
        MeadowButtonVariant variant, MeadowButtonSize size, string? extra, bool busy, string expected)
        => Assert.Equal(expected, MeadowButtonClasses.For(variant, size, extra, busy));

    [Fact]
    public void Join_drops_empty_parts()
        => Assert.Equal("a b", MeadowButtonClasses.Join("a", null, "", "  ", "b"));
}
