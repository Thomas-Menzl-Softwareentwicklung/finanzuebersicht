namespace Finanzuebersicht.Tests.Presentation.Services;

public class AccountFilterStateTests
{
    [Fact]
    public void Set_RaisesChangedOnlyOnRealChange()
    {
        var sut = new AccountFilterState();
        var count = 0;
        sut.Changed += () => count++;

        sut.Set("giro");
        sut.Set("giro");
        sut.Set("  ");

        Assert.Null(sut.AccountId);
        Assert.Equal(2, count);
    }

    [Fact]
    public void Toggle_SameAccountClears_OtherAccountReplaces()
    {
        var sut = new AccountFilterState();

        sut.Toggle("giro");
        Assert.Equal("giro", sut.AccountId);
        sut.Toggle("cc");
        Assert.Equal("cc", sut.AccountId);
        sut.Toggle("cc");
        Assert.Null(sut.AccountId);
    }
}
