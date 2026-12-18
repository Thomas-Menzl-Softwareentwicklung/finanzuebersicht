using System.Text.Json;
using Finanzuebersicht.Application.UseCases.Sync;
using Finanzuebersicht.Constants;
using Finanzuebersicht.Core.Licensing;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Core.Sync;
using Finanzuebersicht.Models;
using NSubstitute;

namespace Finanzuebersicht.Tests.Application.UseCases.Sync;

public class CloudSyncOrchestratorTests
{
    private static readonly JsonSerializerOptions PayloadJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    [Fact]
    public async Task ApplyRemote_WhenRemoteNewer_OverwritesLocalAccount()
    {
        var transport = new FakeCloudSyncTransport();
        var accountRepository = Substitute.For<IAccountRepository>();
        var local = new Account
        {
            Id = "acc-1",
            Name = "Local",
            UpdatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        };
        accountRepository.GetAccountsAsync().Returns([local]);
        var metadataStore = CreateEnabledMetadataStore();
        var sut = CreateSut(transport, metadataStore, accountRepository);

        await sut.StartIfEnabledAsync();
        transport.RaiseRecordsChanged([
            CreateAccountRecord("acc-1", "Remote", new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc))
        ]);
        await sut.WaitForLastApplyForTestsAsync();

        await accountRepository.Received(1).SaveAccountAsync(Arg.Is<Account>(a =>
            a.Id == "acc-1" &&
            a.Name == "Remote" &&
            a.Source == EntitySources.CloudKit &&
            a.UpdatedAt == new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc)));
    }

    [Fact]
    public async Task ApplyRemote_WhenLocalNewer_KeepsLocalAccount()
    {
        var transport = new FakeCloudSyncTransport();
        var accountRepository = Substitute.For<IAccountRepository>();
        var local = new Account
        {
            Id = "acc-1",
            Name = "Local",
            UpdatedAt = new DateTime(2026, 1, 3, 0, 0, 0, DateTimeKind.Utc)
        };
        accountRepository.GetAccountsAsync().Returns([local]);
        var metadataStore = CreateEnabledMetadataStore();
        var sut = CreateSut(transport, metadataStore, accountRepository);

        await sut.StartIfEnabledAsync();
        transport.RaiseRecordsChanged([
            CreateAccountRecord("acc-1", "Remote", new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc))
        ]);
        await sut.WaitForLastApplyForTestsAsync();

        await accountRepository.DidNotReceive().SaveAccountAsync(Arg.Any<Account>());
    }

    [Fact]
    public async Task ApplyRemote_WhenTombstoneRemoteWins_DeletesLocalAndUpsertsTombstone()
    {
        var transport = new FakeCloudSyncTransport();
        var accountRepository = Substitute.For<IAccountRepository>();
        var local = new Account
        {
            Id = "acc-1",
            Name = "Local",
            UpdatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        };
        accountRepository.GetAccountsAsync().Returns([local]);
        var tombstoneStore = Substitute.For<ISyncTombstoneStore>();
        var metadataStore = CreateEnabledMetadataStore();
        var sut = CreateSut(transport, metadataStore, accountRepository, tombstoneStore: tombstoneStore);

        await sut.StartIfEnabledAsync();
        var deletedAt = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc);
        transport.RaiseRecordsChanged([
            new CloudSyncRecordDto
            {
                EntityType = SyncEntityType.Account,
                Id = "acc-1",
                IsTombstone = true,
                DeletedAt = deletedAt
            }
        ]);
        await sut.WaitForLastApplyForTestsAsync();

        await accountRepository.Received(1).DeleteAccountAsync("acc-1");
        await tombstoneStore.Received(1).UpsertAsync(Arg.Is<SyncTombstone>(t =>
            t.EntityType == SyncEntityType.Account &&
            t.Id == "acc-1" &&
            t.DeletedAt == deletedAt));
    }

    [Fact]
    public async Task ApplyRemote_WhenSystemAccountHasDifferentLocalId_DeletesLocalThenSavesRemote()
    {
        var transport = new FakeCloudSyncTransport();
        var accountRepository = Substitute.For<IAccountRepository>();
        var local = new Account
        {
            Id = "sys-b",
            Name = "Girokonto",
            SystemKey = "cash"
        };
        accountRepository.GetAccountsAsync().Returns([local]);
        var metadataStore = CreateEnabledMetadataStore();
        var sut = CreateSut(transport, metadataStore, accountRepository);

        await sut.StartIfEnabledAsync();
        transport.RaiseRecordsChanged([
            CreateAccountRecord("sys-a", "Girokonto", new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc), systemKey: "cash")
        ]);
        await sut.WaitForLastApplyForTestsAsync();

        Received.InOrder(() =>
        {
            accountRepository.DeleteAccountAsync("sys-b");
            accountRepository.SaveAccountAsync(Arg.Is<Account>(a => a.Id == "sys-a" && a.SystemKey == "cash"));
        });
    }

    [Fact]
    public async Task ApplyRemote_WhenSystemCategoryHasDifferentLocalId_DeletesLocalThenSavesRemote()
    {
        var transport = new FakeCloudSyncTransport();
        var categoryRepository = Substitute.For<ICategoryRepository>();
        var local = new Category
        {
            Id = "sys-b",
            Name = "Lebensmittel",
            SystemKey = "food"
        };
        categoryRepository.GetCategoriesAsync().Returns([local]);
        var metadataStore = CreateEnabledMetadataStore();
        var sut = CreateSut(transport, metadataStore, categoryRepository: categoryRepository);

        await sut.StartIfEnabledAsync();
        var remote = new Category
        {
            Id = "sys-a",
            Name = "Lebensmittel",
            SystemKey = "food",
            UpdatedAt = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc)
        };
        transport.RaiseRecordsChanged([
            new CloudSyncRecordDto
            {
                EntityType = SyncEntityType.Category,
                Id = "sys-a",
                UpdatedAt = remote.UpdatedAt,
                PayloadJson = JsonSerializer.Serialize(remote, PayloadJsonOptions),
                IsTombstone = false
            }
        ]);
        await sut.WaitForLastApplyForTestsAsync();

        Received.InOrder(() =>
        {
            categoryRepository.DeleteCategoryAsync("sys-b");
            categoryRepository.SaveCategoryAsync(Arg.Is<Category>(c => c.Id == "sys-a" && c.SystemKey == "food"));
        });
    }

    [Fact]
    public async Task ApplyRemote_WhenLocalExistsWithNullUpdatedAt_AppliesTombstoneDelete()
    {
        var transport = new FakeCloudSyncTransport();
        var accountRepository = Substitute.For<IAccountRepository>();
        var local = new Account
        {
            Id = "acc-1",
            Name = "Local",
            UpdatedAt = null
        };
        accountRepository.GetAccountsAsync().Returns([local]);
        var tombstoneStore = Substitute.For<ISyncTombstoneStore>();
        var metadataStore = CreateEnabledMetadataStore();
        var sut = CreateSut(transport, metadataStore, accountRepository, tombstoneStore: tombstoneStore);

        await sut.StartIfEnabledAsync();
        transport.RaiseRecordsChanged([
            new CloudSyncRecordDto
            {
                EntityType = SyncEntityType.Account,
                Id = "acc-1",
                IsTombstone = true,
                DeletedAt = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc)
            }
        ]);
        await sut.WaitForLastApplyForTestsAsync();

        await accountRepository.Received(1).DeleteAccountAsync("acc-1");
        await tombstoneStore.Received(1).UpsertAsync(Arg.Is<SyncTombstone>(t =>
            t.EntityType == SyncEntityType.Account && t.Id == "acc-1"));
    }

    [Fact]
    public async Task ApplyRemote_WhenLocalNewerThanTombstone_SkipsDeleteAndTombstoneUpsert()
    {
        var transport = new FakeCloudSyncTransport();
        var accountRepository = Substitute.For<IAccountRepository>();
        var local = new Account
        {
            Id = "acc-1",
            Name = "Local",
            UpdatedAt = new DateTime(2026, 1, 3, 0, 0, 0, DateTimeKind.Utc)
        };
        accountRepository.GetAccountsAsync().Returns([local]);
        var tombstoneStore = Substitute.For<ISyncTombstoneStore>();
        var metadataStore = CreateEnabledMetadataStore();
        var sut = CreateSut(transport, metadataStore, accountRepository, tombstoneStore: tombstoneStore);

        await sut.StartIfEnabledAsync();
        transport.RaiseRecordsChanged([
            new CloudSyncRecordDto
            {
                EntityType = SyncEntityType.Account,
                Id = "acc-1",
                IsTombstone = true,
                DeletedAt = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc)
            }
        ]);
        await sut.WaitForLastApplyForTestsAsync();

        await accountRepository.DidNotReceive().DeleteAccountAsync(Arg.Any<string>());
        await tombstoneStore.DidNotReceive().UpsertAsync(Arg.Any<SyncTombstone>());
    }

    [Fact]
    public async Task NotifyLocalUpsert_DebouncesRapidCalls_ToSingleEnqueue()
    {
        for (var i = 0; i < 50; i++)
        {
            var transport = new FakeCloudSyncTransport();
            var accountRepository = Substitute.For<IAccountRepository>();
            var first = new Account { Id = "acc-1", Name = "First", UpdatedAt = DateTime.UtcNow };
            var second = new Account { Id = "acc-1", Name = "Second", UpdatedAt = DateTime.UtcNow };
            accountRepository.GetAccountsAsync().Returns([first], [second]);
            var metadataStore = CreateEnabledMetadataStore();
            var sut = CreateSut(transport, metadataStore, accountRepository);

            await sut.NotifyLocalUpsertAsync(SyncEntityType.Account, "acc-1");
            await sut.NotifyLocalUpsertAsync(SyncEntityType.Account, "acc-1");
            await sut.FlushPendingForTestsAsync();

            Assert.True(transport.EnqueuedUpserts.Count == 1, $"iteration {i}: expected one enqueue, got {transport.EnqueuedUpserts.Count}");
            Assert.Equal("Second", JsonSerializer.Deserialize<Account>(transport.EnqueuedUpserts[0].PayloadJson!, PayloadJsonOptions)!.Name);
            Assert.True(transport.SendChangesCalled);
            Assert.Equal("EnqueueUpsert", transport.CallOrder[0]);
            Assert.Equal("SendChanges", transport.CallOrder[1]);
        }
    }

    [Fact]
    public async Task NotifyLocalDelete_WritesTombstoneAndEnqueuesDelete()
    {
        var transport = new FakeCloudSyncTransport();
        var tombstoneStore = Substitute.For<ISyncTombstoneStore>();
        var metadataStore = CreateEnabledMetadataStore();
        var sut = CreateSut(transport, metadataStore, tombstoneStore: tombstoneStore);

        await sut.NotifyLocalDeleteAsync(SyncEntityType.Account, "acc-1");

        await tombstoneStore.Received(1).UpsertAsync(Arg.Is<SyncTombstone>(t =>
            t.EntityType == SyncEntityType.Account && t.Id == "acc-1"));
        Assert.Single(transport.EnqueuedDeletes);
        Assert.Equal(("acc-1", SyncEntityType.Account), (transport.EnqueuedDeletes[0].id, transport.EnqueuedDeletes[0].type));
    }

    [Fact]
    public async Task SyncNow_FetchesSendsAndUpdatesLastSyncUtc()
    {
        var transport = new FakeCloudSyncTransport();
        var metadata = new SyncMetadata { SyncEnabled = true };
        var metadataStore = Substitute.For<ISyncMetadataStore>();
        metadataStore.GetAsync().Returns(metadata);
        var sut = CreateSut(transport, metadataStore);

        await sut.SyncNowAsync();

        Assert.True(transport.FetchChangesCalled);
        Assert.True(transport.SendChangesCalled);
        Assert.NotNull(metadata.LastSyncUtc);
        await metadataStore.Received(1).SaveAsync(metadata);
    }

    [Fact]
    public async Task NotifyLocalUpsert_ThenStop_FlushesPendingUpsertAndSends()
    {
        var transport = new FakeCloudSyncTransport();
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns([new Account { Id = "acc-1", Name = "Local", UpdatedAt = DateTime.UtcNow }]);
        var metadataStore = CreateEnabledMetadataStore();
        var sut = CreateSut(transport, metadataStore, accountRepository);

        await sut.NotifyLocalUpsertAsync(SyncEntityType.Account, "acc-1");
        await sut.StopAsync();

        Assert.Single(transport.EnqueuedUpserts);
        Assert.True(transport.SendChangesCalled);
        Assert.True(transport.StopCalled);
        Assert.Equal("EnqueueUpsert", transport.CallOrder[0]);
        Assert.Equal("SendChanges", transport.CallOrder[1]);
        Assert.Equal("Stop", transport.CallOrder[2]);
    }

    [Fact]
    public async Task NotifyLocalUpsert_ThenDisableMetadata_DoesNotEnqueueAfterDebounce()
    {
        var transport = new FakeCloudSyncTransport();
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns([new Account { Id = "acc-1", Name = "Local", UpdatedAt = DateTime.UtcNow }]);
        var metadata = new SyncMetadata { SyncEnabled = true };
        var metadataStore = Substitute.For<ISyncMetadataStore>();
        metadataStore.GetAsync().Returns(_ => metadata);
        var sut = CreateSut(transport, metadataStore, accountRepository);

        await sut.NotifyLocalUpsertAsync(SyncEntityType.Account, "acc-1");
        metadata.SyncEnabled = false;
        await Task.Delay(1600);

        Assert.Empty(transport.EnqueuedUpserts);
    }

    [Fact]
    public async Task SyncNow_FlushesPendingUpsertsBeforeSend()
    {
        var transport = new FakeCloudSyncTransport();
        var accountRepository = Substitute.For<IAccountRepository>();
        var first = new Account { Id = "acc-1", Name = "First", UpdatedAt = DateTime.UtcNow };
        var second = new Account { Id = "acc-1", Name = "Second", UpdatedAt = DateTime.UtcNow };
        accountRepository.GetAccountsAsync().Returns([first], [second]);
        var metadataStore = CreateEnabledMetadataStore();
        var sut = CreateSut(transport, metadataStore, accountRepository);

        await sut.NotifyLocalUpsertAsync(SyncEntityType.Account, "acc-1");
        await sut.NotifyLocalUpsertAsync(SyncEntityType.Account, "acc-1");
        await sut.SyncNowAsync();

        Assert.Single(transport.EnqueuedUpserts);
        Assert.Equal("Second", JsonSerializer.Deserialize<Account>(transport.EnqueuedUpserts[0].PayloadJson!, PayloadJsonOptions)!.Name);
        Assert.True(transport.FetchChangesCalled);
        Assert.True(transport.SendChangesCalled);
        Assert.Equal("EnqueueUpsert", transport.CallOrder[0]);
        Assert.Equal("FetchChanges", transport.CallOrder[1]);
        Assert.Equal("SendChanges", transport.CallOrder[2]);
    }

    [Fact]
    public async Task SyncNow_WhenFetchThrows_PersistsLastError()
    {
        var transport = new FakeCloudSyncTransport
        {
            FetchChangesException = new InvalidOperationException("offline")
        };
        var metadata = new SyncMetadata { SyncEnabled = true };
        var metadataStore = Substitute.For<ISyncMetadataStore>();
        metadataStore.GetAsync().Returns(metadata);
        var sut = CreateSut(transport, metadataStore);

        await sut.SyncNowAsync();

        Assert.Equal("offline", metadata.LastError);
        await metadataStore.Received().SaveAsync(Arg.Is<SyncMetadata>(m => m.LastError == "offline"));
    }

    [Fact]
    public async Task SyncNow_OnSuccess_ClearsLastError()
    {
        var transport = new FakeCloudSyncTransport();
        var metadata = new SyncMetadata { SyncEnabled = true, LastError = "old" };
        var metadataStore = Substitute.For<ISyncMetadataStore>();
        metadataStore.GetAsync().Returns(metadata);
        var sut = CreateSut(transport, metadataStore);

        await sut.SyncNowAsync();

        Assert.Null(metadata.LastError);
        Assert.NotNull(metadata.LastSyncUtc);
    }

    [Fact]
    public async Task ApplyRemote_WhenSaveThrows_PersistsLastError()
    {
        var transport = new FakeCloudSyncTransport();
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns([]);
        accountRepository.SaveAccountAsync(Arg.Any<Account>())
            .Returns<Task>(_ => throw new InvalidOperationException("corrupt"));
        var metadata = new SyncMetadata { SyncEnabled = true };
        var metadataStore = Substitute.For<ISyncMetadataStore>();
        metadataStore.GetAsync().Returns(metadata);
        var sut = CreateSut(transport, metadataStore, accountRepository);

        await sut.StartIfEnabledAsync();
        transport.RaiseRecordsChanged([
            CreateAccountRecord("acc-1", "Remote", new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc))
        ]);
        await sut.WaitForLastApplyForTestsAsync();

        Assert.Equal("corrupt", metadata.LastError);
    }

    [Fact]
    public async Task StartIfEnabled_EnqueuesEntitiesNewerThanLastSyncUtc()
    {
        var transport = new FakeCloudSyncTransport();
        var lastSync = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var metadata = new SyncMetadata { SyncEnabled = true, LastSyncUtc = lastSync, SchemaVersionSeen = CloudSyncSchema.CurrentVersion };
        var metadataStore = Substitute.For<ISyncMetadataStore>();
        metadataStore.GetAsync().Returns(metadata);
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns([
            new Account { Id = "acc-1", Name = "Dirty", UpdatedAt = lastSync.AddHours(1) },
            new Account { Id = "acc-2", Name = "Clean", UpdatedAt = lastSync.AddHours(-1) }
        ]);
        var sut = CreateSut(transport, metadataStore, accountRepository);

        await sut.StartIfEnabledAsync();

        Assert.Single(transport.EnqueuedUpserts);
        Assert.Equal("acc-1", transport.EnqueuedUpserts[0].Id);
    }

    [Fact]
    public async Task ApplyRemote_WhenSyncMetaNewerThanCurrent_PausesAndSkipsOtherRecords()
    {
        var transport = new FakeCloudSyncTransport();
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns([]);
        var metadata = new SyncMetadata { SyncEnabled = true, SchemaVersionSeen = CloudSyncSchema.CurrentVersion };
        var metadataStore = Substitute.For<ISyncMetadataStore>();
        metadataStore.GetAsync().Returns(metadata);
        var sut = CreateSut(transport, metadataStore, accountRepository);

        await sut.StartIfEnabledAsync();
        transport.RaiseRecordsChanged([
            new CloudSyncRecordDto
            {
                EntityType = SyncEntityType.SyncMeta,
                Id = CloudSyncSchema.RecordName,
                PayloadJson = """{"schemaVersion":3}""",
                IsTombstone = false
            },
            CreateAccountRecord("acc-1", "Remote", new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc))
        ]);
        await sut.WaitForLastApplyForTestsAsync();

        Assert.Equal(CloudSyncSchema.TooNewError, metadata.LastError);
        Assert.Equal(3, metadata.SchemaVersionSeen);
        await accountRepository.DidNotReceive().SaveAccountAsync(Arg.Any<Account>());

        await sut.SyncNowAsync();
        Assert.False(transport.SendChangesCalled);
    }

    [Fact]
    public async Task ApplyRemote_WhenSyncMetaOlderThanCurrent_RewritesCurrentVersion()
    {
        var transport = new FakeCloudSyncTransport();
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns([]);
        var metadata = new SyncMetadata { SyncEnabled = true, SchemaVersionSeen = CloudSyncSchema.CurrentVersion };
        var metadataStore = Substitute.For<ISyncMetadataStore>();
        metadataStore.GetAsync().Returns(metadata);
        var sut = CreateSut(transport, metadataStore, accountRepository);

        await sut.StartIfEnabledAsync();
        transport.RaiseRecordsChanged([SyncMetaRecord(1)]);
        await sut.WaitForLastApplyForTestsAsync();

        var meta = Assert.Single(transport.EnqueuedUpserts, r => r.EntityType == SyncEntityType.SyncMeta);
        Assert.Equal(2, SchemaVersionOf(meta));
        Assert.Equal(2, metadata.SchemaVersionSeen);
        Assert.Null(metadata.LastError);
        await accountRepository.DidNotReceive().SaveAccountAsync(Arg.Any<Account>());
    }

    [Fact]
    public async Task ApplyRemote_WhenSyncMetaIsCurrentVersion_DoesNotRewrite()
    {
        var transport = new FakeCloudSyncTransport();
        var metadataStore = CreateEnabledMetadataStore();
        var sut = CreateSut(transport, metadataStore);

        await sut.StartIfEnabledAsync();
        transport.RaiseRecordsChanged([SyncMetaRecord(2)]);
        await sut.WaitForLastApplyForTestsAsync();

        Assert.DoesNotContain(transport.EnqueuedUpserts, r => r.EntityType == SyncEntityType.SyncMeta);
    }

    [Fact]
    public async Task StartIfEnabled_WhenSchemaSeenBelowCurrent_EnqueuesSyncMetaAndRaisesSeen()
    {
        var transport = new FakeCloudSyncTransport();
        var metadata = new SyncMetadata { SyncEnabled = true, SchemaVersionSeen = 1 };
        var metadataStore = Substitute.For<ISyncMetadataStore>();
        metadataStore.GetAsync().Returns(metadata);
        var sut = CreateSut(transport, metadataStore);

        await sut.StartIfEnabledAsync();

        var meta = Assert.Single(transport.EnqueuedUpserts, r => r.EntityType == SyncEntityType.SyncMeta);
        Assert.Equal(CloudSyncSchema.RecordName, meta.Id);
        Assert.Equal(2, SchemaVersionOf(meta));
        Assert.Equal(2, metadata.SchemaVersionSeen);
        await metadataStore.Received().SaveAsync(metadata);
    }

    [Fact]
    public async Task StartIfEnabled_WhenSchemaSeenIsCurrent_DoesNotEnqueueSyncMeta()
    {
        var transport = new FakeCloudSyncTransport();
        var metadataStore = CreateEnabledMetadataStore();
        var sut = CreateSut(transport, metadataStore);

        await sut.StartIfEnabledAsync();

        Assert.DoesNotContain(transport.EnqueuedUpserts, r => r.EntityType == SyncEntityType.SyncMeta);
    }

    [Fact]
    public async Task StartIfEnabled_AfterOlderAppPausedForThisSchema_RefetchesEverythingAndClearsError()
    {
        // 1.28 saw schema 2, paused and skipped that fetch batch; the device now runs 1.29.
        var transport = new FakeCloudSyncTransport();
        var metadata = new SyncMetadata
        {
            SyncEnabled = true,
            SchemaVersionSeen = 2,
            LastError = CloudSyncSchema.TooNewError
        };
        var metadataStore = Substitute.For<ISyncMetadataStore>();
        metadataStore.GetAsync().Returns(metadata);
        var sut = CreateSut(transport, metadataStore);

        await sut.StartIfEnabledAsync();

        Assert.True(transport.CallOrder.IndexOf("ResetEngineState") is >= 0 and var reset
            && reset < transport.CallOrder.IndexOf("Start"));
        Assert.Null(metadata.LastError);
        Assert.Equal(CloudSyncSchema.CurrentVersion, metadata.AppSchemaVersion);
    }

    [Fact]
    public async Task StartIfEnabled_AfterOlderAppPausedEvenWithoutStoredError_Refetches()
    {
        // 1.28 may have cleared LastError in the same SyncNow run; the version gap alone counts.
        var transport = new FakeCloudSyncTransport();
        var metadata = new SyncMetadata { SyncEnabled = true, SchemaVersionSeen = 2 };
        var metadataStore = Substitute.For<ISyncMetadataStore>();
        metadataStore.GetAsync().Returns(metadata);
        var sut = CreateSut(transport, metadataStore);

        await sut.StartIfEnabledAsync();

        Assert.Contains("ResetEngineState", transport.CallOrder);
    }

    [Fact]
    public async Task StartIfEnabled_WhenThisAppVersionAlreadyRan_DoesNotRefetch()
    {
        var transport = new FakeCloudSyncTransport();
        var sut = CreateSut(transport, CreateEnabledMetadataStore());

        await sut.StartIfEnabledAsync();
        await sut.StartIfEnabledAsync();

        Assert.DoesNotContain("ResetEngineState", transport.CallOrder);
    }

    [Fact]
    public async Task StartIfEnabled_UpgradeFromUnpausedOlderApp_RaisesSchemaWithoutRefetch()
    {
        var transport = new FakeCloudSyncTransport();
        var metadata = new SyncMetadata { SyncEnabled = true, SchemaVersionSeen = 1 };
        var metadataStore = Substitute.For<ISyncMetadataStore>();
        metadataStore.GetAsync().Returns(metadata);
        var sut = CreateSut(transport, metadataStore);

        await sut.StartIfEnabledAsync();

        Assert.DoesNotContain("ResetEngineState", transport.CallOrder);
        Assert.Equal(CloudSyncSchema.CurrentVersion, metadata.AppSchemaVersion);
    }

    [Fact]
    public async Task SyncNow_WhenFetchPausesForNewerSchema_KeepsPauseAndError()
    {
        var transport = new FakeCloudSyncTransport();
        var metadata = new SyncMetadata { SyncEnabled = true, SchemaVersionSeen = CloudSyncSchema.CurrentVersion, AppSchemaVersion = CloudSyncSchema.CurrentVersion };
        var metadataStore = Substitute.For<ISyncMetadataStore>();
        metadataStore.GetAsync().Returns(metadata);
        var sut = CreateSut(transport, metadataStore);
        await sut.StartIfEnabledAsync();
        transport.RecordsDuringFetch = [SyncMetaRecord(CloudSyncSchema.CurrentVersion + 1)];

        await sut.SyncNowAsync();

        Assert.Equal(CloudSyncSchema.TooNewError, metadata.LastError);
        Assert.Equal(CloudSyncSchema.CurrentVersion + 1, metadata.SchemaVersionSeen);
        Assert.Null(metadata.LastSyncUtc);
    }

    [Fact]
    public async Task ApplyRemote_RecurringWithContract_SavesContractAndPriceHistory()
    {
        var transport = new FakeCloudSyncTransport();
        var recurringRepository = Substitute.For<IRecurringTransactionRepository>();
        recurringRepository.GetRecurringTransactionsAsync().Returns([]);
        var sut = CreateSut(transport, CreateEnabledMetadataStore(), recurringRepository: recurringRepository);
        var updatedAt = new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc);
        var remote = new RecurringTransaction
        {
            Id = "rt-1",
            Titel = "Fitnessstudio",
            Betrag = 39.90m,
            UpdatedAt = updatedAt,
            Contract = new ContractTerms
            {
                MinimumTermEnd = new DateTime(2027, 3, 31),
                NoticePeriod = 4,
                NoticePeriodUnit = NoticePeriodUnit.Weeks,
                RenewalMonths = 0,
                CancellationReminderDays = 7
            },
            PriceHistory = [new PriceChange { ValidFrom = new DateTime(2026, 1, 1), Amount = 39.90m }]
        };

        await sut.StartIfEnabledAsync();
        transport.RaiseRecordsChanged([
            new CloudSyncRecordDto
            {
                EntityType = SyncEntityType.RecurringTransaction,
                Id = "rt-1",
                UpdatedAt = updatedAt,
                PayloadJson = JsonSerializer.Serialize(remote, PayloadJsonOptions),
                IsTombstone = false
            }
        ]);
        await sut.WaitForLastApplyForTestsAsync();

        await recurringRepository.Received(1).SaveRecurringTransactionAsync(Arg.Is<RecurringTransaction>(r =>
            r.Id == "rt-1"
            && r.Contract != null
            && r.Contract.MinimumTermEnd == new DateTime(2027, 3, 31)
            && r.Contract.NoticePeriod == 4
            && r.Contract.NoticePeriodUnit == NoticePeriodUnit.Weeks
            && r.Contract.RenewalMonths == 0
            && r.Contract.CancellationReminderDays == 7
            && r.PriceHistory.Count == 1
            && r.PriceHistory[0].Amount == 39.90m));
    }

    [Fact]
    public async Task StartIfEnabled_WhenEntitlementMissing_DoesNotStart()
    {
        var transport = new FakeCloudSyncTransport();
        var metadataStore = CreateEnabledMetadataStore();
        var license = Substitute.For<ILicenseService>();
        license.CanUseCloudSync.Returns(false);
        var sut = CreateSut(transport, metadataStore, licenseService: license);

        await sut.StartIfEnabledAsync();
        await sut.SyncNowAsync();
        await sut.NotifyLocalUpsertAsync(SyncEntityType.Account, "acc-1");

        Assert.False(transport.StartCalled);
        Assert.False(transport.FetchChangesCalled);
        Assert.False(transport.SendChangesCalled);
        Assert.Empty(transport.EnqueuedUpserts);
    }

    [Fact]
    public async Task NotifyLocalUpsert_WhenSyncDisabled_IsNoOp()
    {
        var transport = new FakeCloudSyncTransport();
        var accountRepository = Substitute.For<IAccountRepository>();
        accountRepository.GetAccountsAsync().Returns([new Account { Id = "acc-1", Name = "Local" }]);
        var metadataStore = Substitute.For<ISyncMetadataStore>();
        metadataStore.GetAsync().Returns(new SyncMetadata { SyncEnabled = false });
        var sut = CreateSut(transport, metadataStore, accountRepository);

        await sut.NotifyLocalUpsertAsync(SyncEntityType.Account, "acc-1");
        await sut.FlushPendingForTestsAsync();

        Assert.Empty(transport.EnqueuedUpserts);
        await accountRepository.DidNotReceive().SaveAccountAsync(Arg.Any<Account>());
    }

    [Fact]
    public async Task SyncNow_ReportsWhetherLocalDataIsCurrent()
    {
        var ok = CreateSut(new FakeCloudSyncTransport(), CreateEnabledMetadataStore());
        Assert.True(await ok.SyncNowAsync());

        var offline = CreateSut(new FakeCloudSyncTransport { FetchChangesException = new IOException("offline") }, CreateEnabledMetadataStore());
        Assert.False(await offline.SyncNowAsync());

        var off = Substitute.For<ISyncMetadataStore>();
        off.GetAsync().Returns(new SyncMetadata { SyncEnabled = false });
        Assert.True(await CreateSut(new FakeCloudSyncTransport(), off).SyncNowAsync());

        Assert.False(await CreateSut(new FakeCloudSyncTransport(), CreatePausedMetadataStore()).SyncNowAsync());
    }

    [Fact]
    public async Task NotifyLocalDelete_WhilePausedForNewerSchema_StoresTombstoneWithoutSending()
    {
        var transport = new FakeCloudSyncTransport();
        var tombstoneStore = Substitute.For<ISyncTombstoneStore>();
        var sut = CreateSut(transport, CreatePausedMetadataStore(), tombstoneStore: tombstoneStore);

        await sut.NotifyLocalDeleteAsync(SyncEntityType.Transaction, "tx-1");

        await tombstoneStore.Received(1).UpsertAsync(Arg.Is<SyncTombstone>(t => t.Id == "tx-1"));
        Assert.Empty(transport.EnqueuedDeletes);
    }

    [Fact]
    public async Task NotifyLocalDelete_WhenSyncIsOff_StoresNothing()
    {
        var tombstoneStore = Substitute.For<ISyncTombstoneStore>();
        var off = Substitute.For<ISyncMetadataStore>();
        off.GetAsync().Returns(new SyncMetadata { SyncEnabled = false });

        await CreateSut(new FakeCloudSyncTransport(), off, tombstoneStore: tombstoneStore)
            .NotifyLocalDeleteAsync(SyncEntityType.Transaction, "tx-1");

        await tombstoneStore.DidNotReceive().UpsertAsync(Arg.Any<SyncTombstone>());
    }

    [Fact]
    public async Task StartIfEnabled_SendsDeletionsMadeSinceLastSync_ButNotForRestoredEntities()
    {
        var lastSync = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        var metadataStore = Substitute.For<ISyncMetadataStore>();
        metadataStore.GetAsync().Returns(new SyncMetadata
        {
            SyncEnabled = true, LastSyncUtc = lastSync,
            SchemaVersionSeen = CloudSyncSchema.CurrentVersion, AppSchemaVersion = CloudSyncSchema.CurrentVersion
        });
        var accounts = Substitute.For<IAccountRepository>();
        accounts.GetAccountsAsync().Returns([new Account { Id = "restored", Name = "Giro", UpdatedAt = lastSync }]);
        var tombstones = Substitute.For<ISyncTombstoneStore>();
        tombstones.GetAllAsync().Returns(
        [
            new SyncTombstone { EntityType = SyncEntityType.Account, Id = "old", DeletedAt = lastSync.AddDays(-1) },
            new SyncTombstone { EntityType = SyncEntityType.Account, Id = "paused", DeletedAt = lastSync.AddDays(1) },
            new SyncTombstone { EntityType = SyncEntityType.Account, Id = "restored", DeletedAt = lastSync.AddDays(1) }
        ]);
        var transport = new FakeCloudSyncTransport();

        await CreateSut(transport, metadataStore, accounts, tombstoneStore: tombstones).StartIfEnabledAsync();

        Assert.Equal((SyncEntityType.Account, "paused", lastSync.AddDays(1)), Assert.Single(transport.EnqueuedDeletes));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(3, true)]
    public async Task ApplyRemote_LocallyDeletedEntity_ComesBackOnlyWhenRemoteIsNewer(int remoteDay, bool expectSaved)
    {
        var accounts = Substitute.For<IAccountRepository>();
        accounts.GetAccountsAsync().Returns([]);
        var tombstones = Substitute.For<ISyncTombstoneStore>();
        tombstones.GetAllAsync().Returns(
            [new SyncTombstone { EntityType = SyncEntityType.Account, Id = "acc-1", DeletedAt = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc) }]);
        var transport = new FakeCloudSyncTransport();
        var sut = CreateSut(transport, CreateEnabledMetadataStore(), accounts, tombstoneStore: tombstones);

        await sut.StartIfEnabledAsync();
        transport.RaiseRecordsChanged([CreateAccountRecord("acc-1", "Remote", new DateTime(2026, 1, remoteDay, 0, 0, 0, DateTimeKind.Utc))]);
        await sut.WaitForLastApplyForTestsAsync();

        await accounts.Received(expectSaved ? 1 : 0).SaveAccountAsync(Arg.Any<Account>());
    }

    private static ISyncMetadataStore CreatePausedMetadataStore()
    {
        var store = Substitute.For<ISyncMetadataStore>();
        store.GetAsync().Returns(new SyncMetadata
        {
            SyncEnabled = true, SchemaVersionSeen = CloudSyncSchema.CurrentVersion + 1, AppSchemaVersion = CloudSyncSchema.CurrentVersion
        });
        return store;
    }

    private static CloudSyncRecordDto CreateAccountRecord(string id, string name, DateTime updatedAt, string? systemKey = null)
    {
        var account = new Account { Id = id, Name = name, UpdatedAt = updatedAt, SystemKey = systemKey };
        return new CloudSyncRecordDto
        {
            EntityType = SyncEntityType.Account,
            Id = id,
            UpdatedAt = updatedAt,
            PayloadJson = JsonSerializer.Serialize(account, PayloadJsonOptions),
            IsTombstone = false
        };
    }

    private static CloudSyncRecordDto SyncMetaRecord(int version) => new()
    {
        EntityType = SyncEntityType.SyncMeta,
        Id = CloudSyncSchema.RecordName,
        PayloadJson = $$"""{"schemaVersion":{{version}}}""",
        IsTombstone = false
    };

    private static int SchemaVersionOf(CloudSyncRecordDto record)
    {
        using var doc = JsonDocument.Parse(record.PayloadJson!);
        return doc.RootElement.GetProperty("schemaVersion").GetInt32();
    }

    private static ISyncMetadataStore CreateEnabledMetadataStore()
    {
        var metadataStore = Substitute.For<ISyncMetadataStore>();
        metadataStore.GetAsync().Returns(new SyncMetadata { SyncEnabled = true, SchemaVersionSeen = CloudSyncSchema.CurrentVersion, AppSchemaVersion = CloudSyncSchema.CurrentVersion });
        return metadataStore;
    }

    private static CloudSyncOrchestrator CreateSut(
        FakeCloudSyncTransport transport,
        ISyncMetadataStore metadataStore,
        IAccountRepository? accountRepository = null,
        ICategoryRepository? categoryRepository = null,
        ITransactionRepository? transactionRepository = null,
        IRecurringTransactionRepository? recurringRepository = null,
        ISparZielRepository? sparZielRepository = null,
        ICsvImportProfileStore? csvImportProfileStore = null,
        ISyncTombstoneStore? tombstoneStore = null,
        ILicenseService? licenseService = null)
    {
        if (accountRepository is null)
        {
            accountRepository = Substitute.For<IAccountRepository>();
            accountRepository.GetAccountsAsync().Returns([]);
        }

        if (categoryRepository is null)
        {
            categoryRepository = Substitute.For<ICategoryRepository>();
            categoryRepository.GetCategoriesAsync().Returns([]);
        }

        if (transactionRepository is null)
        {
            transactionRepository = Substitute.For<ITransactionRepository>();
            transactionRepository.GetAllTransactionsAsync(Arg.Any<CancellationToken>()).Returns([]);
        }

        if (recurringRepository is null)
        {
            recurringRepository = Substitute.For<IRecurringTransactionRepository>();
            recurringRepository.GetRecurringTransactionsAsync().Returns([]);
        }

        if (sparZielRepository is null)
        {
            sparZielRepository = Substitute.For<ISparZielRepository>();
            sparZielRepository.GetSparZieleAsync().Returns([]);
        }

        if (csvImportProfileStore is null)
        {
            csvImportProfileStore = Substitute.For<ICsvImportProfileStore>();
            csvImportProfileStore.GetUserProfilesAsync().Returns([]);
        }

        tombstoneStore ??= Substitute.For<ISyncTombstoneStore>();

        if (licenseService is null)
        {
            licenseService = Substitute.For<ILicenseService>();
            licenseService.CanUseCloudSync.Returns(true);
        }

        return new CloudSyncOrchestrator(
            transport,
            metadataStore,
            tombstoneStore,
            accountRepository,
            categoryRepository,
            transactionRepository,
            recurringRepository,
            sparZielRepository,
            csvImportProfileStore,
            licenseService);
    }

    private sealed class FakeCloudSyncTransport : ICloudSyncTransport
    {
        public bool IsSupported => true;
        public event EventHandler<IReadOnlyList<CloudSyncRecordDto>>? RecordsChanged;
        public List<CloudSyncRecordDto> EnqueuedUpserts { get; } = [];
        public List<(SyncEntityType type, string id, DateTime deletedAt)> EnqueuedDeletes { get; } = [];
        public bool StartCalled { get; private set; }
        public bool FetchChangesCalled { get; private set; }
        public bool SendChangesCalled { get; private set; }
        public bool StopCalled { get; private set; }
        public Exception? FetchChangesException { get; set; }
        public List<string> CallOrder { get; } = [];

        public void RaiseRecordsChanged(IReadOnlyList<CloudSyncRecordDto> records) =>
            RecordsChanged?.Invoke(this, records);

        public Task<CloudSyncAccountStatus> GetAccountStatusAsync(CancellationToken ct = default) =>
            Task.FromResult(CloudSyncAccountStatus.Available);

        public Task<bool> IsZoneEmptyAsync(CancellationToken ct = default) =>
            Task.FromResult(true);

        public Task StartAsync(CancellationToken ct = default)
        {
            CallOrder.Add("Start");
            StartCalled = true;
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken ct = default)
        {
            CallOrder.Add("Stop");
            StopCalled = true;
            return Task.CompletedTask;
        }

        public Task EnqueueUpsertAsync(CloudSyncRecordDto record, CancellationToken ct = default)
        {
            CallOrder.Add("EnqueueUpsert");
            EnqueuedUpserts.Add(record);
            return Task.CompletedTask;
        }

        public Task EnqueueDeleteAsync(SyncEntityType type, string id, DateTime deletedAt, CancellationToken ct = default)
        {
            EnqueuedDeletes.Add((type, id, deletedAt));
            return Task.CompletedTask;
        }

        public Task FetchChangesAsync(CancellationToken ct = default)
        {
            CallOrder.Add("FetchChanges");
            FetchChangesCalled = true;
            if (FetchChangesException is not null)
            {
                throw FetchChangesException;
            }

            if (RecordsDuringFetch is not null)
            {
                RaiseRecordsChanged(RecordsDuringFetch);
            }

            return Task.CompletedTask;
        }

        public Task SendChangesAsync(CancellationToken ct = default)
        {
            CallOrder.Add("SendChanges");
            SendChangesCalled = true;
            return Task.CompletedTask;
        }

        public IReadOnlyList<CloudSyncRecordDto>? RecordsDuringFetch { get; set; }

        public Task ResetEngineStateAsync(CancellationToken ct = default)
        {
            CallOrder.Add("ResetEngineState");
            return Task.CompletedTask;
        }
    }
}
