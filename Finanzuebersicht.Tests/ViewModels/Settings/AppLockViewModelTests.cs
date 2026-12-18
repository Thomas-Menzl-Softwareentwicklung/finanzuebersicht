using Finanzuebersicht.Resources.Strings;
using Finanzuebersicht.Core.AppLock;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Presentation.Services.AppLock;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Tests.ViewModels.Settings;

public class AppLockViewModelTests
{
    [Fact]
    public async Task InitializeAsync_UsesFiveMinuteDefaultAndAvailableHost()
    {
        var viewModel = Create();

        await viewModel.LoadCommand.ExecuteAsync(null);

        Assert.Equal(300, viewModel.SelectedDelaySeconds);
        Assert.False(viewModel.IsEnabled);
        Assert.True(viewModel.IsAvailable);
        Assert.Equal(new[] { 0, 60, 300, 900 }, viewModel.DelayOptions.Select(x => x.Seconds));
    }

    [Fact]
    public async Task ApplyAsync_AuthenticationCancel_DoesNotEnableAppLock()
    {
        var store = new TestStore(AppLockOptions.Default);
        var viewModel = Create(store, AuthenticationResult.Cancelled);
        await viewModel.LoadCommand.ExecuteAsync(null);
        viewModel.IsEnabled = true;
        await WaitForApplyAsync(viewModel);

        Assert.Equal(AppLockOptions.Default, await store.LoadAsync());
        Assert.False(viewModel.IsEnabled);
        Assert.Equal(0, store.Saves);
    }

    [Fact]
    public async Task ApplyAsync_UnavailableHost_LeavesFeatureDisabled()
    {
        var store = new TestStore(AppLockOptions.Default);
        var viewModel = Create(store, isAvailable: false);
        await viewModel.LoadCommand.ExecuteAsync(null);
        viewModel.IsEnabled = true;
        await WaitForApplyAsync(viewModel);

        Assert.False(viewModel.IsEnabled);
        Assert.Equal(0, store.Saves);
        Assert.False(string.IsNullOrWhiteSpace(viewModel.StatusText));
    }

    [Fact]
    public async Task Load_DoesNotSave()
    {
        var store = new TestStore(new AppLockOptions(true, 60));
        var viewModel = Create(store);

        await viewModel.LoadCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsEnabled);
        Assert.Equal(60, viewModel.SelectedDelaySeconds);
        Assert.Equal(0, store.Saves);
    }

    [Fact]
    public async Task TogglingEnabled_AfterLoad_SavesOnce()
    {
        var store = new TestStore(AppLockOptions.Default);
        var viewModel = Create(store);
        await viewModel.LoadCommand.ExecuteAsync(null);

        viewModel.IsEnabled = true;
        await WaitForApplyAsync(viewModel);

        Assert.Equal(1, store.Saves);
        Assert.True((await store.LoadAsync()).Enabled);
    }

    [Fact]
    public async Task ChangingDelay_AfterEnabling_Saves()
    {
        var store = new TestStore(AppLockOptions.Default);
        var viewModel = Create(store);
        await viewModel.LoadCommand.ExecuteAsync(null);
        viewModel.IsEnabled = true;
        await WaitForApplyAsync(viewModel);

        viewModel.SelectedDelayOption = viewModel.DelayOptions.Single(o => o.Seconds == 60);
        await WaitForApplyAsync(viewModel);

        Assert.Equal(new AppLockOptions(true, 60), await store.LoadAsync());
        Assert.Equal(2, store.Saves);
    }

    [Fact]
    public async Task CancelledAuthentication_RevertsWithoutSecondApply()
    {
        var store = new TestStore(AppLockOptions.Default);
        var authentication = new TestAuthentication(AuthenticationResult.Succeeded, true);
        var viewModel = Create(store, authentication);
        await viewModel.LoadCommand.ExecuteAsync(null);
        viewModel.SelectedDelayOption = viewModel.DelayOptions.Single(o => o.Seconds == 60);
        viewModel.IsEnabled = true;
        await WaitForApplyAsync(viewModel);
        var savesBefore = store.Saves;
        authentication.Result = AuthenticationResult.Cancelled;

        // A longer delay needs Face ID; cancelling must revert without re-applying.
        viewModel.SelectedDelayOption = viewModel.DelayOptions.Single(o => o.Seconds == 900);
        await WaitForApplyAsync(viewModel);

        Assert.Equal(60, viewModel.SelectedDelaySeconds);
        Assert.Equal(savesBefore, store.Saves);
        Assert.Equal(2, authentication.Calls);
        Assert.Equal("AppLock_ChangeCancelled", viewModel.StatusText);
    }

    [Fact]
    public async Task ChangeWhileAuthenticationPending_IsSavedAfterwards()
    {
        var store = new TestStore(AppLockOptions.Default);
        var authentication = new TestAuthentication(AuthenticationResult.Succeeded, true);
        var viewModel = Create(store, authentication);
        await viewModel.LoadCommand.ExecuteAsync(null);
        authentication.Pending = new TaskCompletionSource<AuthenticationResult>();

        viewModel.IsEnabled = true;
        viewModel.SelectedDelayOption = viewModel.DelayOptions.Single(o => o.Seconds == 60);
        authentication.Pending.SetResult(AuthenticationResult.Succeeded);
        await WaitForApplyAsync(viewModel);

        Assert.Equal(new AppLockOptions(true, 60), await store.LoadAsync());
        Assert.Equal(60, viewModel.SelectedDelaySeconds);
    }

    [Fact]
    public async Task SummaryText_ReflectsState()
    {
        var store = new TestStore(AppLockOptions.Default);
        var viewModel = Create(store);
        await viewModel.LoadCommand.ExecuteAsync(null);
        Assert.Equal("AppLock_SummaryOff", viewModel.SummaryText);

        viewModel.SelectedDelayOption = viewModel.DelayOptions.Single(o => o.Seconds == 60);
        viewModel.IsEnabled = true;
        await WaitForApplyAsync(viewModel);

        Assert.Contains("AppLock_OneMinute", viewModel.SummaryText);
    }

    private static async Task WaitForApplyAsync(AppLockViewModel viewModel)
    {
        // A finished apply may start a follow-up apply for changes made while it ran.
        while (viewModel.ApplyCommand.ExecutionTask is { IsCompleted: false } task)
            await task;
    }

    private static AppLockViewModel Create(TestStore? store = null, AuthenticationResult result = AuthenticationResult.Succeeded, bool isAvailable = true)
        => Create(store ?? new TestStore(AppLockOptions.Default), new TestAuthentication(result, isAvailable));

    private static AppLockViewModel Create(TestStore store, TestAuthentication authentication)
    {
        var coordinator = new AppLockCoordinator(store, authentication, TimeProvider.System);
        var localization = Substitute.For<ILocalizationService>();
        localization.GetString(Arg.Any<string>()).Returns(call => call.Arg<string>());
        localization.GetString(ResourceKeys.AppLock_SummaryOn).Returns("AppLock_SummaryOn {0}");
        return new AppLockViewModel(coordinator, store, authentication, localization);
    }

    private sealed class TestStore(AppLockOptions options) : IAppLockSettingsStore
    {
        public int Saves { get; private set; }
        public Task<AppLockOptions> LoadAsync(CancellationToken cancellationToken = default) => Task.FromResult(options);
        public Task SaveAsync(AppLockOptions value, CancellationToken cancellationToken = default)
        {
            Saves++;
            options = value;
            return Task.CompletedTask;
        }
    }

    private sealed class TestAuthentication(AuthenticationResult result, bool available) : IDeviceAuthenticationService
    {
        public AuthenticationResult Result { get; set; } = result;
        public int Calls { get; private set; }
        public TaskCompletionSource<AuthenticationResult>? Pending { get; set; }
        public Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default) => Task.FromResult(available);
        public Task<AuthenticationResult> AuthenticateAsync(string reason, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Pending?.Task ?? Task.FromResult(Result);
        }
    }
}
