namespace Finanzuebersicht.Tests.Presentation.Services;

public class AccountFilterStateTests
{
    [Fact]
    public void Toggle_AddsAndRemovesAccounts_EmptyMeansAll()
    {
        var sut = new AccountFilterState();
        Assert.False(sut.IsActive);

        sut.Toggle("giro");
        sut.Toggle("cc");
        Assert.True(sut.IsActive);
        Assert.True(sut.Contains("giro"));
        Assert.True(sut.Contains("cc"));

        sut.Toggle("giro");
        Assert.False(sut.Contains("giro"));
        Assert.Equal(new[] { "cc" }, sut.AccountIds);

        sut.Toggle("cc");
        Assert.False(sut.IsActive);
    }

    [Fact]
    public void Clear_ResetsToAllAccounts_RaisesChangedOnlyWhenActive()
    {
        var sut = new AccountFilterState();
        var count = 0;
        sut.Changed += () => count++;

        sut.Clear();
        Assert.Equal(0, count);

        sut.Toggle("giro");
        sut.Toggle("cc");
        sut.Clear();

        Assert.False(sut.IsActive);
        Assert.Equal(3, count);
    }

    [Fact]
    public void Toggle_IgnoresBlankIds()
    {
        var sut = new AccountFilterState();
        var count = 0;
        sut.Changed += () => count++;

        sut.Toggle("  ");

        Assert.False(sut.IsActive);
        Assert.Equal(0, count);
    }

    [Fact]
    public void ShowOnly_ReplacesFilterWithThatAccount()
    {
        var sut = new AccountFilterState();
        sut.Toggle("giro");
        sut.Toggle("cc");
        var count = 0;
        sut.Changed += () => count++;

        sut.ShowOnly("tagesgeld");
        sut.ShowOnly("tagesgeld");

        Assert.Equal(new[] { "tagesgeld" }, sut.AccountIds);
        Assert.Equal(1, count);
    }
}
