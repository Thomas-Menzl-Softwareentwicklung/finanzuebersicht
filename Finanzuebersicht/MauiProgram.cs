using System.Reflection;
using CommunityToolkit.Maui;
using Finanzuebersicht.Application.DependencyInjection;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Core.Services.ScreenshotDemo;
using Finanzuebersicht.Infrastructure;
using Finanzuebersicht.Presentation.DependencyInjection;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Services;
using Finanzuebersicht.ViewModels;
using Finanzuebersicht.Views;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

#if MACCATALYST || IOS
using Microsoft.Maui.Controls.PlatformConfiguration;
using Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific;
#endif

namespace Finanzuebersicht;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
#if (IOS || MACCATALYST) && DEBUG
		// Before DI / DataPathResolver — XCTest launchArguments live in NSProcessInfo, not Environment.
		ScreenshotDemoLaunchOptions.PlatformArgsProvider = () =>
			Foundation.NSProcessInfo.ProcessInfo.Arguments.Select(a => (string)a);
#elif ANDROID && DEBUG
		ScreenshotDemoLaunchOptions.PlatformArgsProvider = Platforms.Android.DebugLaunchArguments.Read;
#endif

		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.UseMauiCommunityToolkit()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

#if MACCATALYST || IOS
		// FastShellRenderer removed: with UIScene (iOS 27 / Mac Catalyst SDK) custom Shell
		// renderers aborted when switching to Verwaltung. Use stock Shell handlers only.
		builder.ConfigureMauiHandlers(handlers =>
		{
			// Mac Catalyst uses the iOS picker: scrolling fires SelectedItem/Date immediately and
			// can freeze the UI when pickers live inside a ScrollView. Only commit on Done.
			Microsoft.Maui.Handlers.PickerHandler.Mapper.AppendToMapping("WhenFinishedSelection", (handler, view) =>
			{
				if (view is Microsoft.Maui.Controls.Picker picker)
					picker.On<iOS>().SetUpdateMode(UpdateMode.WhenFinished);
			});
			Microsoft.Maui.Handlers.DatePickerHandler.Mapper.AppendToMapping("WhenFinishedSelection", (handler, view) =>
			{
				if (view is Microsoft.Maui.Controls.DatePicker datePicker)
					Finanzuebersicht.Controls.DatePickerProperties.ApplyUpdateMode(datePicker);
			});
			Microsoft.Maui.Handlers.TimePickerHandler.Mapper.AppendToMapping("WhenFinishedSelection", (handler, view) =>
			{
				if (view is Microsoft.Maui.Controls.TimePicker timePicker)
					timePicker.On<iOS>().SetUpdateMode(UpdateMode.WhenFinished);
			});
			// Signed amounts use the numbers-and-punctuation keyboard and mirror the native text.
			Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping(nameof(IEntry.Keyboard), (handler, view) =>
			{
				if (view is Microsoft.Maui.Controls.Entry entry)
					Finanzuebersicht.Controls.SignedAmountEntry.Apply(entry);
			});
		});
#endif

		// Services
		// Clock for testable current time
		builder.Services.AddSingleton<Finanzuebersicht.Core.Services.IClock, Finanzuebersicht.Core.Services.SystemClock>();
		builder.Services.AddSingleton<Finanzuebersicht.Core.AppLock.IAppLockSettingsStore, Finanzuebersicht.Services.AppLock.DeviceAppLockSettingsStore>();
		// DeviceOwnerAuthentication provides the device-code fallback on iOS and the login-password fallback on Mac.
#if IOS || MACCATALYST
		builder.Services.AddSingleton<TimeProvider, Finanzuebersicht.Infrastructure.Services.AppleContinuousTimeProvider>();
		builder.Services.AddSingleton<Finanzuebersicht.Core.AppLock.IDeviceAuthenticationService, Finanzuebersicht.Services.AppLock.AppleDeviceAuthenticationService>();
#else
		builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);
		builder.Services.AddSingleton<Finanzuebersicht.Core.AppLock.IDeviceAuthenticationService, Finanzuebersicht.Services.AppLock.UnavailableDeviceAuthenticationService>();
#endif
		builder.Services.AddSingleton<Finanzuebersicht.Core.AppLock.IAppLockCoordinator, Finanzuebersicht.Presentation.Services.AppLock.AppLockCoordinator>();
		builder.Services.AddSingleton<Finanzuebersicht.Presentation.Services.AppLock.AppLockEntryGate>();
		builder.Services.AddSingleton<Finanzuebersicht.Presentation.Services.AppLock.AppLockSceneRegistry>();
#if IOS || MACCATALYST
		builder.Services.AddSingleton<Finanzuebersicht.Services.AppLock.IAppLockLifecycleBridge, Finanzuebersicht.Services.AppLock.AppleAppLockBridge>();
#else
		builder.Services.AddSingleton<Finanzuebersicht.Services.AppLock.IAppLockLifecycleBridge, Finanzuebersicht.Services.AppLock.UnavailableAppLockLifecycleBridge>();
#endif
#if APP_DISTRIBUTION_STORE
		builder.Services.AddSingleton<Finanzuebersicht.Core.Licensing.IDistributionChannelProvider>(
			_ => new Finanzuebersicht.Core.Licensing.FixedDistributionChannelProvider(
				Finanzuebersicht.Core.Licensing.DistributionChannel.Store));
#if IOS || MACCATALYST
		builder.Services.AddSingleton<Finanzuebersicht.Core.Licensing.IStoreBillingService, Finanzuebersicht.Services.Billing.StoreKitBillingService>();
#else
		builder.Services.AddSingleton<Finanzuebersicht.Core.Licensing.IStoreBillingService, Finanzuebersicht.Core.Licensing.UnavailableStoreBillingService>();
#endif
#else
		// Default: Direct (GitHub / self-built Windows & Mac) — full local Pro, no Cloud Sync / StoreKit
		builder.Services.AddSingleton<Finanzuebersicht.Core.Licensing.IDistributionChannelProvider>(
			_ => new Finanzuebersicht.Core.Licensing.FixedDistributionChannelProvider(
				Finanzuebersicht.Core.Licensing.DistributionChannel.Direct));
		builder.Services.AddSingleton<Finanzuebersicht.Core.Licensing.IStoreBillingService, Finanzuebersicht.Core.Licensing.UnavailableStoreBillingService>();
#endif
		builder.Services.AddInfrastructureServices();
#if ((IOS || MACCATALYST) || (__IOS__ || __MACCATALYST__)) && APP_DISTRIBUTION_STORE
		// Cloud Sync is a Store-only feature; Direct builds keep Infrastructure's
		// NullCloudSyncTransport and therefore never touch CloudKit.
		builder.Services.Replace(
			Microsoft.Extensions.DependencyInjection.ServiceDescriptor
				.Singleton<Finanzuebersicht.Core.Sync.ICloudSyncTransport,
					Finanzuebersicht.Platforms.iOS.CloudKitSyncTransport>());
#endif
		// App Group inbox/presets are iPhone-only (widget). Mac Catalyst has no App Group entitlement —
		// keep File* stores from Infrastructure.
#if IOS && !MACCATALYST
		builder.Services.AddSingleton<Finanzuebersicht.Core.Services.IQuickExpenseInboxStore, AppGroupQuickExpenseInboxStore>();
		// Resolve App Group path lazily on each Load/Save (not at DI build — often null that early).
		builder.Services.AddSingleton<Finanzuebersicht.Core.Services.IQuickExpenseWidgetPresetStore>(sp =>
			new Finanzuebersicht.Infrastructure.Services.MirroredQuickExpenseWidgetPresetStore(
				Finanzuebersicht.Infrastructure.Services.DataPathResolver.ResolveDataDir(
					sp.GetRequiredService<Finanzuebersicht.Core.Services.ISettingsService>()),
				AppGroupQuickExpenseInboxStore.TryGetContainerPath,
				sp.GetService<Microsoft.Extensions.Logging.ILogger<Finanzuebersicht.Infrastructure.Services.MirroredQuickExpenseWidgetPresetStore>>(),
				sp.GetService<Microsoft.Extensions.Logging.ILogger<Finanzuebersicht.Infrastructure.Services.FileQuickExpenseWidgetPresetStore>>()));
#endif
		builder.Services.AddApplicationUseCases();

		builder.Services.AddSingleton<ThemeService>();
		builder.Services.AddSingleton<ILocalizationService, LocalizationService>();
		builder.Services.AddSingleton<INavigationService, ShellNavigationService>();
		builder.Services.AddSingleton<IDialogService, ShellDialogService>();
		builder.Services.AddSingleton<IExternalBrowser, MauiExternalBrowser>();
		builder.Services.AddSingleton<IFeedbackService, MauiFeedbackService>();
		builder.Services.AddSingleton<IOnboardingCoordinator, OnboardingCoordinator>();
#if IOS || MACCATALYST
		builder.Services.AddSingleton<Finanzuebersicht.Presentation.Services.Notifications.ILocalNotificationService, Finanzuebersicht.Services.Notifications.AppleLocalNotificationService>();
#else
		builder.Services.AddSingleton<Finanzuebersicht.Presentation.Services.Notifications.ILocalNotificationService, Finanzuebersicht.Presentation.Services.Notifications.UnavailableLocalNotificationService>();
#endif
#if (IOS || MACCATALYST) && APP_DISTRIBUTION_STORE
		builder.Services.AddSingleton<Finanzuebersicht.Presentation.Services.AppReview.IAppReviewService, Finanzuebersicht.Services.AppReview.AppleAppReviewService>();
#else
		builder.Services.AddSingleton<Finanzuebersicht.Presentation.Services.AppReview.IAppReviewService, Finanzuebersicht.Presentation.Services.AppReview.UnavailableAppReviewService>();
#endif
		builder.Services.AddSingleton<IMainThreadDispatcher, MauiMainThreadDispatcher>();
		builder.Services.AddSingleton<Finanzuebersicht.Presentation.Services.IFilePicker, MauiFilePicker>();
		builder.Services.AddSingleton<IAppEvents, AppEvents>();
		builder.Services.AddSingleton<IWidgetTimelineReloader, MauiWidgetTimelineReloader>();
		builder.Services.AddSingleton<Finanzuebersicht.Presentation.Services.Widgets.IWidgetSnapshotWriter, AppGroupWidgetSnapshotWriter>();
		builder.Services.AddSingleton<Finanzuebersicht.Presentation.Services.Widgets.IWidgetSettingsStore, PreferencesWidgetSettingsStore>();
		builder.Services.AddSingleton<Finanzuebersicht.Presentation.Services.Widgets.IWidgetSnapshotRefresher, Finanzuebersicht.Presentation.Services.Widgets.WidgetSnapshotRefresher>();
		builder.Services.AddSingleton<ICreateFormModalService, CreateFormModalService>();
		builder.Services.AddSingleton<IProOverviewService, ProOverviewSheetService>();
		builder.Services.AddTransient<ProOverviewPage>();
		builder.Services.AddSingleton<ICategoryCreateSheetService, CategoryCreateSheetService>();
		builder.Services.AddSingleton<IAccountCreateSheetService, AccountCreateSheetService>();
		builder.Services.AddSingleton<ISparZielCreateSheetService, SparZielCreateSheetService>();
		builder.Services.AddSingleton<IRecurringTransactionCreateSheetService, RecurringTransactionCreateSheetService>();
		builder.Services.AddSingleton<ITransactionCreateSheetService, TransactionCreateSheetService>();
		builder.Services.AddSingleton<ITransactionExportSheetService, TransactionExportSheetService>();
		builder.Services.AddSingleton<ITransferCreateSheetService, TransferCreateSheetService>();
		builder.Services.AddSingleton<IQuickExpenseCaptureSheetService, QuickExpenseCaptureSheetService>();
		builder.Services.AddSingleton<IImportSessionStore, ImportSessionStore>();
		builder.Services.AddSingleton<IFolderPicker, MauiFolderPicker>();
		builder.Services.AddSingleton<IFileSaver, MauiFileSaver>();
		builder.Services.AddSingleton<IThemeService>(sp => sp.GetRequiredService<ThemeService>());

		builder.Services.AddPresentationViewModels(Assembly.GetExecutingAssembly());

		// Pages
		builder.Services.AddTransient<DashboardPage>();
		builder.Services.AddTransient<TransactionsPage>();
		builder.Services.AddTransient<TransactionDetailPage>();
		builder.Services.AddTransient<TransferDetailPage>();
		builder.Services.AddTransient<RecurringTransactionsPage>();
		builder.Services.AddTransient<RecurringTransactionDetailPage>();
        builder.Services.AddTransient<RecurringInstanceShiftPage>();
		builder.Services.AddTransient<CategoriesPage>(sp =>
		{
			try
			{
				var vm = sp.GetRequiredService<CategoriesViewModel>();
				var logger = sp.GetService<Microsoft.Extensions.Logging.ILogger<CategoriesPage>>();
				return new CategoriesPage(vm, logger);
			}
			catch (Exception ex)
			{
				CrashLog.Write("CategoriesPage DI/create failed", ex);
				throw;
			}
		});
		builder.Services.AddTransient<CategoryDetailPage>();
		builder.Services.AddTransient<AccountDetailPage>();
		builder.Services.AddTransient<SettingsPage>();
		builder.Services.AddTransient<SettingsAppLockPage>();
		builder.Services.AddTransient<SettingsDataPage>();
		builder.Services.AddTransient<SettingsPurchasesPage>();
		builder.Services.AddTransient<SettingsWidgetsPage>();
		builder.Services.AddTransient<SettingsAboutPage>();
		builder.Services.AddTransient<SettingsNotificationsPage>();
		builder.Services.AddTransient<MonthReviewPage>();
		builder.Services.AddTransient<SparZielePage>();
		builder.Services.AddTransient<SparZielDetailPage>();
		builder.Services.AddTransient<BackupListPage>();
		builder.Services.AddTransient<ImportPreviewPage>();
		builder.Services.AddTransient<ImportMappingPage>();
		builder.Services.AddTransient<CashflowPage>();
		builder.Services.AddTransient<OnboardingPage>();
		builder.Services.AddTransient<QuickExpenseCapturePage>();

#if DEBUG
		builder.Logging.AddDebug();
#endif

		var app = builder.Build();

#if DEBUG
		// Before App construction resolves data stores — isolated DataPath for --screenshot-demo.
		ScreenshotDemoBootstrap.TryApplyAsync(app.Services.GetRequiredService<ISettingsService>());
#endif

		return app;
	}
}
