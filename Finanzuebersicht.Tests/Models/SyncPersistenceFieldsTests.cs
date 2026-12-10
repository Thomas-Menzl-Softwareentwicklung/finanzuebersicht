using System.Text.Json;
using Finanzuebersicht.Constants;
using Finanzuebersicht.Models;

namespace Finanzuebersicht.Tests.Models;

public class SyncPersistenceFieldsTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    [Fact]
    public void Deserialize_LegacyAccountJson_WithoutSyncFields_LeavesThemNull()
    {
        const string json = """
            [
              {
                "id": "acc-1",
                "name": "Giro",
                "type": 0,
                "isArchived": false,
                "openingBalance": 100.5
              }
            ]
            """;

        var accounts = JsonSerializer.Deserialize<List<Account>>(json, JsonOptions);

        Assert.NotNull(accounts);
        Assert.Single(accounts!);
        Assert.Equal("acc-1", accounts[0].Id);
        Assert.Equal("Giro", accounts[0].Name);
        Assert.Null(accounts[0].ExternalId);
        Assert.Null(accounts[0].Source);
        Assert.Null(accounts[0].UpdatedAt);
    }

    [Fact]
    public void Deserialize_LegacyTransactionJson_WithoutSyncFields_LeavesThemNull()
    {
        const string json = """
            [
              {
                "id": "tx-1",
                "betrag": 12.3,
                "titel": "Brot",
                "datum": "2026-03-10T00:00:00",
                "kategorieId": "cat-1",
                "typ": 1,
                "verwendungszweck": ""
              }
            ]
            """;

        var transactions = JsonSerializer.Deserialize<List<Transaction>>(json, JsonOptions);

        Assert.NotNull(transactions);
        Assert.Single(transactions!);
        Assert.Equal("tx-1", transactions[0].Id);
        Assert.Null(transactions[0].ExternalId);
        Assert.Null(transactions[0].Source);
        Assert.Null(transactions[0].UpdatedAt);
    }

    [Theory]
    [InlineData(typeof(Account))]
    [InlineData(typeof(Transaction))]
    [InlineData(typeof(Category))]
    [InlineData(typeof(RecurringTransaction))]
    [InlineData(typeof(SparZiel))]
    public void Roundtrip_PersistsExternalIdSourceAndUpdatedAt(Type entityType)
    {
        var updatedAt = new DateTime(2026, 8, 8, 10, 0, 0, DateTimeKind.Utc);
        object entity = entityType.Name switch
        {
            nameof(Account) => new Account
            {
                Id = "acc-1",
                Name = "Giro",
                ExternalId = "ck-acc-1",
                Source = EntitySources.CloudKit,
                UpdatedAt = updatedAt
            },
            nameof(Transaction) => new Transaction
            {
                Id = "tx-1",
                Titel = "Test",
                Betrag = 1m,
                ExternalId = "ob-tx-1",
                Source = EntitySources.OpenBanking,
                UpdatedAt = updatedAt
            },
            nameof(Category) => new Category
            {
                Id = "cat-1",
                Name = "Essen",
                ExternalId = "ck-cat-1",
                Source = EntitySources.CloudKit,
                UpdatedAt = updatedAt
            },
            nameof(RecurringTransaction) => new RecurringTransaction
            {
                Id = "rt-1",
                Titel = "Miete",
                Betrag = 800m,
                ExternalId = "ck-rt-1",
                Source = EntitySources.CloudKit,
                UpdatedAt = updatedAt
            },
            nameof(SparZiel) => new SparZiel
            {
                Id = "sz-1",
                Titel = "Urlaub",
                ZielBetrag = 1000m,
                ExternalId = "ck-sz-1",
                Source = EntitySources.CloudKit,
                UpdatedAt = updatedAt
            },
            _ => throw new InvalidOperationException(entityType.Name)
        };

        var json = JsonSerializer.Serialize(entity, entityType, JsonOptions);
        var loaded = JsonSerializer.Deserialize(json, entityType, JsonOptions);

        Assert.NotNull(loaded);
        Assert.Equal(GetProp(entity, "ExternalId"), GetProp(loaded!, "ExternalId"));
        Assert.Equal(GetProp(entity, "Source"), GetProp(loaded!, "Source"));
        Assert.Equal(GetProp(entity, "UpdatedAt"), GetProp(loaded!, "UpdatedAt"));
    }

    [Fact]
    public void Deserialize_LegacyRecurringJson_WithoutContractFields_UsesDefaults()
    {
        const string json = """
            [
              {
                "id": "rt-1",
                "titel": "Fitnessstudio",
                "betrag": 39.9,
                "reminderDaysBefore": 3
              }
            ]
            """;

        var items = JsonSerializer.Deserialize<List<RecurringTransaction>>(json, JsonOptions);

        Assert.NotNull(items);
        var recurring = Assert.Single(items!);
        Assert.Null(recurring.Contract);
        Assert.NotNull(recurring.PriceHistory);
        Assert.Empty(recurring.PriceHistory);
        Assert.Equal(3, recurring.ReminderDaysBefore);
        Assert.Equal(39.9m, recurring.Betrag);
    }

    [Theory]
    [InlineData(NoticePeriodUnit.Days, 14, 0)]
    [InlineData(NoticePeriodUnit.Weeks, 4, 12)]
    [InlineData(NoticePeriodUnit.Months, 3, 12)]
    public void RoundTrip_RecurringWithContractAndPriceHistory_IsUnchanged(NoticePeriodUnit unit, int notice, int renewalMonths)
    {
        var recurring = new RecurringTransaction
        {
            Id = "rt-1",
            Titel = "Fitnessstudio",
            Betrag = 39.90m,
            Contract = new ContractTerms
            {
                MinimumTermEnd = new DateTime(2027, 3, 31),
                NoticePeriod = notice,
                NoticePeriodUnit = unit,
                RenewalMonths = renewalMonths,
                CancellationReminderDays = 14
            },
            PriceHistory =
            [
                new PriceChange { ValidFrom = new DateTime(2025, 1, 1), Amount = 34.90m },
                new PriceChange { ValidFrom = new DateTime(2026, 1, 1), Amount = 39.90m }
            ]
        };

        var json = JsonSerializer.Serialize(recurring, JsonOptions);
        var loaded = JsonSerializer.Deserialize<RecurringTransaction>(json, JsonOptions);

        Assert.NotNull(loaded?.Contract);
        Assert.Equal(new DateTime(2027, 3, 31), loaded!.Contract!.MinimumTermEnd);
        Assert.Equal(notice, loaded.Contract.NoticePeriod);
        Assert.Equal(unit, loaded.Contract.NoticePeriodUnit);
        Assert.Equal(renewalMonths, loaded.Contract.RenewalMonths);
        Assert.Equal(14, loaded.Contract.CancellationReminderDays);
        Assert.Collection(loaded.PriceHistory,
            p => { Assert.Equal(new DateTime(2025, 1, 1), p.ValidFrom); Assert.Equal(34.90m, p.Amount); },
            p => { Assert.Equal(new DateTime(2026, 1, 1), p.ValidFrom); Assert.Equal(39.90m, p.Amount); });
    }

    [Fact]
    public void RoundTrip_RecurringWithoutContract_KeepsNull()
    {
        var recurring = new RecurringTransaction { Id = "rt-2", Titel = "Miete", Betrag = 800m };

        var json = JsonSerializer.Serialize(recurring, JsonOptions);
        var loaded = JsonSerializer.Deserialize<RecurringTransaction>(json, JsonOptions);

        Assert.Contains("\"contract\": null", json);
        Assert.NotNull(loaded);
        Assert.Null(loaded!.Contract);
        Assert.Empty(loaded.PriceHistory);
    }

    [Fact]
    public void PriceHistory_JsonNull_LoadsAsEmptyList()
    {
        var recurring = JsonSerializer.Deserialize<RecurringTransaction>("""{"id":"r-1","priceHistory":null}""", JsonOptions)!;

        Assert.NotNull(recurring.PriceHistory);
        Assert.Empty(recurring.PriceHistory);
    }

    [Fact]
    public void PriceHistory_SetNull_IsEmptyList()
    {
        var recurring = new RecurringTransaction { PriceHistory = null! };

        Assert.NotNull(recurring.PriceHistory);
        Assert.Empty(recurring.PriceHistory);
    }

    [Fact]
    public void PriceCheckedUntil_RoundTrips()
    {
        var json = JsonSerializer.Serialize(new RecurringTransaction { PriceCheckedUntil = new DateTime(2026, 11, 1) }, JsonOptions);

        Assert.Contains("priceCheckedUntil", json);
        Assert.Equal(new DateTime(2026, 11, 1), JsonSerializer.Deserialize<RecurringTransaction>(json, JsonOptions)!.PriceCheckedUntil);
    }

    private static object? GetProp(object instance, string name)
        => instance.GetType().GetProperty(name)!.GetValue(instance);
}
