using Finanzuebersicht.Models;
using Finanzuebersicht.Presentation;

namespace Finanzuebersicht.Tests.Presentation;

public class TransactionRowTextTests
{
    private static readonly Dictionary<string, string> Categories = new() { ["cat-ent"] = "Unterhaltung" };
    private static readonly Dictionary<string, string> TwoAccounts = new() { ["acc-giro"] = "Girokonto", ["acc-cc"] = "Kreditkarte" };
    private static readonly Dictionary<string, string> OneAccount = new() { ["acc-giro"] = "Girokonto" };

    [Fact]
    public void BuildSubtitle_CategoryAccountAndRecurring()
    {
        var t = new Transaction { KategorieId = "cat-ent", AccountId = "acc-cc", DauerauftragId = "rec-1" };

        var text = TransactionRowText.BuildSubtitle(t, Categories, TwoAccounts, "Dauerauftrag");

        Assert.Equal("Unterhaltung · Kreditkarte · Dauerauftrag", text);
    }

    [Fact]
    public void BuildSubtitle_HidesAccountWhenOnlyOneExists()
    {
        var t = new Transaction { KategorieId = "cat-ent", AccountId = "acc-giro" };

        var text = TransactionRowText.BuildSubtitle(t, Categories, OneAccount, "Dauerauftrag");

        Assert.Equal("Unterhaltung", text);
    }

    [Fact]
    public void BuildSubtitle_SkipsUnknownCategoryAndAccount()
    {
        var t = new Transaction { KategorieId = "missing", AccountId = "missing" };

        var text = TransactionRowText.BuildSubtitle(t, Categories, TwoAccounts, "Dauerauftrag");

        Assert.Equal(string.Empty, text);
    }

    [Fact]
    public void BuildSubtitle_NullMapsAreTolerated()
    {
        var t = new Transaction { KategorieId = "cat-ent", DauerauftragId = "rec-1" };

        var text = TransactionRowText.BuildSubtitle(t, null, null, "Recurring");

        Assert.Equal("Recurring", text);
    }
}
