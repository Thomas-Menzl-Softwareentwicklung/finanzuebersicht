using Finanzuebersicht.Application.UseCases.RecurringTransactions;
﻿using System.Globalization;
using Finanzuebersicht.Application.UseCases;
using Finanzuebersicht.Application.UseCases.ScreenshotDemo;
using Finanzuebersicht.Application.UseCases.Sync;
using Finanzuebersicht.Application.UseCases.Transactions;
using Finanzuebersicht.Core.Constants;
using Finanzuebersicht.Core.Licensing;
using Finanzuebersicht.Core.Services;
using Finanzuebersicht.Navigation;
using Finanzuebersicht.Presentation;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Services;
using Finanzuebersicht.Services.AppLock;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Finanzuebersicht;

public partial class App : global::Microsoft.Maui.Controls.Application
{
	private readonly IRecurringGenerationService _recurringGenerationService;
	private readonly InitializeAppDataUseCase _initializeAppDataUseCase;
	private readonly ThemeService _themeService;
	private readonly ProcessQuickExpenseInboxUseCase _processQuickExpenseInboxUseCase;
	private readonly ILicenseService _licenseService;
	private readonly INavigationService _navigationService;
	private readonly IAppEvents _appEvents;
	private readonly IAppLockLifecycleBridge _appLockLifecycleBridge;
	private readonly Finanzuebersicht.Core.AppLock.IAppLockCoordinator _appLockCoordinator;
	private readonly IQuickExpenseWidgetPresetStore? _quickExpenseWidgetPresetStore;
	private readonly Finanzuebersicht.Presentation.Services.Widgets.IWidgetSnapshotRefresher? _widgetSnapshotRefresher;
	private readonly Finanzuebersicht.Presentation.Services.Notifications.RecurringNotificationScheduler? _recurringNotifications;
	private readonly SeedScreenshotDemoDataUseCase _seedScreenshotDemoDataUseCase;
	private readonly StartCloudSyncUseCase _startCloudSyncUseCase;
	private readonly DetectPriceChangesUseCase _detectPriceChangesUseCase;
	private readonly ILogger<App>? _logger;
	private readonly string _savedTheme;
	private readonly bool _screenshotDemoMode;
	private Uri? _pendingAppLink;
	private bool _startupComplete;
	private static Uri? _pendingAppLinkBeforeApp;
	internal bool AppLockCanAccessContent => _appLockCoordinator.CanAccessContent;

	/// <summary>
	/// Entry from UIScene OpenUrl / WillConnect (custom scheme). Queues until Shell is ready.
	/// </summary>
	public static void EnqueueAppLink(Uri uri)
	{
		if (Current is App app)
			app.ReceiveAppLink(uri);
		else
			_pendingAppLinkBeforeApp = uri;
	}

	public App(
		InitializeAppDataUseCase initializeAppDataUseCase,
		IRecurringGenerationService recurringGenerationService,
		ISettingsService settings,
		ThemeService themeService,
		ILocalizationService localizationService,
		IDisplayCurrencyService displayCurrency,
		ProcessQuickExpenseInboxUseCase processQuickExpenseInboxUseCase,
		SeedScreenshotDemoDataUseCase seedScreenshotDemoDataUseCase,
		StartCloudSyncUseCase startCloudSyncUseCase,
		DetectPriceChangesUseCase detectPriceChangesUseCase,
		ILicenseService licenseService,
		INavigationService navigationService,
		IAppEvents appEvents,
		IAppLockLifecycleBridge appLockLifecycleBridge,
		Finanzuebersicht.Core.AppLock.IAppLockCoordinator appLockCoordinator,
		IQuickExpenseWidgetPresetStore? quickExpenseWidgetPresetStore = null,
		Finanzuebersicht.Presentation.Services.Widgets.IWidgetSnapshotRefresher? widgetSnapshotRefresher = null,
		Finanzuebersicht.Presentation.Services.Notifications.RecurringNotificationScheduler? recurringNotifications = null,
		ILogger<App>? logger = null)
	{
		_appEvents = appEvents;
		_widgetSnapshotRefresher = ScreenshotDemoBootstrap.IsActive() ? null : widgetSnapshotRefresher;
		// Demo mode (store screenshots) never plans notifications.
		_recurringNotifications = ScreenshotDemoBootstrap.IsActive() ? null : recurringNotifications;
		_appEvents.DataChanged += RequestWidgetSnapshotRefresh;
		_appEvents.LanguageChanged += RequestWidgetSnapshotRefresh;
		_appEvents.DataChanged += RequestNotificationReschedule;
		_appEvents.LanguageChanged += RequestNotificationReschedule;
		_appEvents.CurrencyChanged += RequestWidgetSnapshotRefresh;
		_appLockLifecycleBridge = appLockLifecycleBridge;
		_appLockCoordinator = appLockCoordinator;
		_appLockCoordinator.StateChanged += OnAppLockStateChanged;
		_screenshotDemoMode = ScreenshotDemoBootstrap.IsActive();

		// Sprache vor InitializeComponent setzen, damit XAML-Bindings korrekt aufgelöst werden
		localizationService.Initialize();
		localizationService.LanguageChanged += () =>
		{
			_appEvents.NotifyLanguageChanged();
			if (!_screenshotDemoMode)
				PublishWidgetSharedState();
		};
		displayCurrency.Changed += () =>
		{
			_appEvents.NotifyCurrencyChanged();
			CurrencyRefreshRegistry.RefreshAll();
		};

		InitializeComponent();
		_recurringGenerationService = recurringGenerationService;
		_detectPriceChangesUseCase = detectPriceChangesUseCase;
		_initializeAppDataUseCase = initializeAppDataUseCase;
		_themeService = themeService;
		_processQuickExpenseInboxUseCase = processQuickExpenseInboxUseCase;
		_licenseService = licenseService;
		_navigationService = navigationService;
		_quickExpenseWidgetPresetStore = quickExpenseWidgetPresetStore;
		_seedScreenshotDemoDataUseCase = seedScreenshotDemoDataUseCase;
		_startCloudSyncUseCase = startCloudSyncUseCase;
		_logger = logger;

		// Gespeichertes Theme anwenden (MAUI-Ebene); Screenshot-Demo erzwingt Light ohne Settings-Persistenz
		_savedTheme = _screenshotDemoMode
			? ThemeValues.Light
			: settings.Get(SettingsKeys.Theme, ThemeValues.System);
		_themeService.Apply(_savedTheme);

		if (_pendingAppLinkBeforeApp is not null)
		{
			_pendingAppLink = _pendingAppLinkBeforeApp;
			_pendingAppLinkBeforeApp = null;
		}
	}

	internal void ReceiveAppLink(Uri uri)
	{
		MainThread.BeginInvokeOnMainThread(async () =>
		{
			try
			{
				if (!_startupComplete || Shell.Current is null)
				{
					_pendingAppLink = uri;
					return;
				}

				if (!_appLockCoordinator.CanAccessContent)
				{
					_pendingAppLink = uri;
					return;
				}

				await HandleAppLinkAsync(uri);
			}
			catch (Exception ex)
			{
				_logger?.LogError(ex, "App-Link (Scene) fehlgeschlagen: {Uri}", uri);
			}
		});
	}

	private void OnAppLockStateChanged()
	{
		if (!_appLockCoordinator.CanAccessContent || !_startupComplete || _pendingAppLink is null)
			return;

		var pending = _pendingAppLink;
		_pendingAppLink = null;
		ReceiveAppLink(pending);
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		var window = new Window(new AppShell());

#if MACCATALYST
		if (_screenshotDemoMode)
			ApplyMacScreenshotDemoWindowSize(window);
		else
			ApplyDesktopWindowSize(window);
#elif WINDOWS
		ApplyDesktopWindowSize(window);
#endif

		// UIKit-Style nach Window-Erstellung setzen
		window.Created += (_, _) =>
		{
			_appLockLifecycleBridge.Attach(window);
			_themeService.Apply(_savedTheme);
#if MACCATALYST
			if (_screenshotDemoMode)
				ApplyMacScreenshotDemoWindowSize(window);
			else
				ApplyDesktopWindowSize(window);
#endif
		};

		window.Resumed += async (_, _) =>
		{
			try
			{
				await _licenseService.RefreshAsync();
				if (_screenshotDemoMode)
					return;

				PublishWidgetSharedState();
				await _recurringGenerationService.GeneratePendingRecurringTransactionsAsync();
				await ProcessQuickExpenseInboxAsync();
				// A price found on stale data would overwrite newer edits from other devices at the next sync.
				if (await RunCloudSyncIfEnabledAsync())
					await DetectPriceChangesAsync();
				await RefreshWidgetSnapshotAsync();
				await SyncLocalNotificationsAsync();
			}
			catch (Exception ex)
			{
				_logger?.LogError(ex, "Dauerauftrag-Generierung / Quick-Expense-Inbox / Cloud-Sync bei Resume fehlgeschlagen");
			}
		};

		return window;
	}

#if MACCATALYST || WINDOWS
	/// <summary>Keep list/filter layouts usable; default size for first launch.</summary>
	private static void ApplyDesktopWindowSize(Window window)
	{
		const double minWidth = 960;
		const double minHeight = 640;
		const double defaultWidth = 1200;
		const double defaultHeight = 800;

		window.MinimumWidth = minWidth;
		window.MinimumHeight = minHeight;
		if (window.Width < minWidth)
			window.Width = defaultWidth;
		if (window.Height < minHeight)
			window.Height = defaultHeight;

#if MACCATALYST
		if (window.Handler?.PlatformView is UIKit.UIWindow uiWindow &&
		    uiWindow.WindowScene?.SizeRestrictions is { } restrictions)
		{
			restrictions.MinimumSize = new CoreGraphics.CGSize(minWidth, minHeight);
		}
#endif
	}
#endif

#if MACCATALYST
	/// <summary>
	/// App Store Mac shots are 16:10 (1280×800 or 2560×1600). Lock the demo window so
	/// a Retina capture of 1280×800 points lands on 2560×1600 pixels.
	/// </summary>
	private static void ApplyMacScreenshotDemoWindowSize(Window window)
	{
		const double width = 1280;
		const double height = 800;
		window.Width = width;
		window.Height = height;
		window.MinimumWidth = width;
		window.MinimumHeight = height;
		window.MaximumWidth = width;
		window.MaximumHeight = height;

		if (window.Handler?.PlatformView is UIKit.UIWindow uiWindow &&
		    uiWindow.WindowScene?.SizeRestrictions is { } restrictions)
		{
			var size = new CoreGraphics.CGSize(width, height);
			restrictions.MinimumSize = size;
			restrictions.MaximumSize = size;
		}
	}
#endif

	protected override async void OnStart()
	{
		base.OnStart();
		try
		{
			await _initializeAppDataUseCase.ExecuteAsync();
			if (_screenshotDemoMode)
			{
				await ScreenshotDemoBootstrap.TrySeedAsync(_seedScreenshotDemoDataUseCase);
				// Dashboard OnAppearing may race with OnStart — notify now and again after
				// pages have subscribed to DataChanged.
				_appEvents.NotifyDataChanged();
				_ = MainThread.InvokeOnMainThreadAsync(async () =>
				{
					await Task.Delay(500);
					_appEvents.NotifyDataChanged();
					try { await ScreenshotDemoBootstrap.TryOpenSceneAsync(); }
					catch (Exception ex) { CrashLog.Write("Screenshot scene failed", ex); }
				});
			}
			await _licenseService.RefreshAsync();
			if (!_screenshotDemoMode)
			{
				await EnsureWidgetPresetsMirroredAsync();
				PublishWidgetSharedState();
				await _recurringGenerationService.GeneratePendingRecurringTransactionsAsync();
				await ProcessQuickExpenseInboxAsync();
				// A price found on stale data would overwrite newer edits from other devices at the next sync.
				if (await RunCloudSyncIfEnabledAsync())
					await DetectPriceChangesAsync();
				await RefreshWidgetSnapshotAsync();
				await SyncLocalNotificationsAsync();
				IPlatformApplication.Current?.Services
					.GetService<Finanzuebersicht.Presentation.Services.AppReview.AppReviewCoordinator>()?.TrackFirstUse();
			}
		}
		catch (Exception ex)
		{
			_logger?.LogError(ex, "App-Initialisierung fehlgeschlagen");
		}
		finally
		{
			_startupComplete = true;
			var pending = _pendingAppLink;
			_pendingAppLink = null;
			if (pending is not null)
			{
				try
				{
					if (_appLockCoordinator.CanAccessContent)
						await HandleAppLinkAsync(pending);
					else
						_pendingAppLink = pending;
				}
				catch (Exception ex)
				{
					_logger?.LogError(ex, "Pending App-Link fehlgeschlagen: {Uri}", pending);
				}
			}
		}
	}

	protected override void OnAppLinkRequestReceived(Uri uri)
	{
		base.OnAppLinkRequestReceived(uri);
		ReceiveAppLink(uri);
	}

	internal async Task HandleAppLinkAsync(Uri uri)
	{
		if (!_appLockCoordinator.CanAccessContent)
		{
			_pendingAppLink = uri;
			return;
		}

		if (!string.Equals(uri.Scheme, "finanzuebersicht", StringComparison.OrdinalIgnoreCase))
			return;

		var host = uri.Host;
		if (string.IsNullOrEmpty(host) && uri.AbsolutePath.StartsWith("/", StringComparison.Ordinal))
			host = uri.AbsolutePath.Trim('/');

		if (string.Equals(host, "notification", StringComparison.OrdinalIgnoreCase))
		{
			await HandleNotificationLinkAsync(uri);
			return;
		}

		if (string.Equals(host, "pro", StringComparison.OrdinalIgnoreCase))
		{
			await HandleProLinkAsync(uri);
			return;
		}

		if (!string.Equals(host, "quick-expense", StringComparison.OrdinalIgnoreCase))
			return;

		var amount = string.Empty;
		var title = string.Empty;
		foreach (var part in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
		{
			var eq = part.IndexOf('=');
			if (eq <= 0)
				continue;
			var key = Uri.UnescapeDataString(part[..eq]);
			var value = Uri.UnescapeDataString(part[(eq + 1)..]);
			if (string.Equals(key, "amount", StringComparison.OrdinalIgnoreCase))
				amount = value;
			else if (string.Equals(key, "title", StringComparison.OrdinalIgnoreCase))
				title = value;
		}

		await MainThread.InvokeOnMainThreadAsync(async () =>
		{
			// Wait briefly if Shell is still wiring up after cold start.
			for (var i = 0; i < 20 && Shell.Current is null; i++)
				await Task.Delay(50);

			if (Shell.Current is null)
			{
				_pendingAppLink = uri;
				_logger?.LogWarning("Shell not ready for App-Link; queued {Uri}", uri);
				return;
			}

			var parameters = new Dictionary<string, object>
			{
				[NavigationQueryKeys.Amount] = amount,
				[NavigationQueryKeys.Title] = title
			};

			// Land on Transaktionen (Schnell lives there), then open capture with prefill.
			await _navigationService.GoToAsync(Routes.TransactionsTab);
			await _navigationService.GoToAsync(Routes.QuickExpenseCapture, parameters);
		});
	}

	/// <summary>Widget tap without Pro (<c>finanzuebersicht://pro</c>): open the Pro overview.</summary>
	private async Task HandleProLinkAsync(Uri uri)
	{
		var proOverview = IPlatformApplication.Current?.Services.GetService<IProOverviewService>();
		if (proOverview is null)
			return;

		await MainThread.InvokeOnMainThreadAsync(async () =>
		{
			for (var i = 0; i < 20 && Shell.Current is null; i++)
				await Task.Delay(50);

			if (Shell.Current is null)
			{
				_pendingAppLink = uri;
				_logger?.LogWarning("Shell not ready for App-Link; queued {Uri}", uri);
				return;
			}

			await proOverview.ShowAsync(new Finanzuebersicht.ViewModels.ProOverviewRequest(
				Finanzuebersicht.ViewModels.ProOverviewSource.Widget));
		});
	}

	private void RequestWidgetSnapshotRefresh() => _widgetSnapshotRefresher?.RequestRefresh();

	private void RequestNotificationReschedule() => _recurringNotifications?.RequestReschedule();

	private async Task RefreshWidgetSnapshotAsync()
	{
		if (_widgetSnapshotRefresher is null)
			return;
		await _widgetSnapshotRefresher.RefreshNowAsync();
	}

	/// <summary>A tapped local notification, forwarded by the platform delegate as <c>finanzuebersicht://notification?…</c>.</summary>
	private async Task HandleNotificationLinkAsync(Uri uri)
	{
		var data = new Dictionary<string, string>(StringComparer.Ordinal);
		foreach (var part in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
		{
			var eq = part.IndexOf('=');
			if (eq > 0)
				data[Uri.UnescapeDataString(part[..eq])] = Uri.UnescapeDataString(part[(eq + 1)..]);
		}

		DateTime? delivered = data.TryGetValue("delivered", out var raw)
			&& DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsed)
				? parsed.ToLocalTime()
				: null;

		var router = IPlatformApplication.Current?.Services.GetService<Finanzuebersicht.Presentation.Services.Notifications.NotificationTapRouter>();
		if (router is null)
			return;

		await MainThread.InvokeOnMainThreadAsync(() => router.HandleAsync(data, delivered));
	}

	/// <summary>
	/// Re-plans local notifications with the current language and data, or cancels them when off. Never prompts.
	/// Runs after auto-booking and sync, so already booked standing orders are not reminded.
	/// </summary>
	private async Task SyncLocalNotificationsAsync()
	{
		var scheduler = IPlatformApplication.Current?.Services.GetService<Finanzuebersicht.Presentation.Services.Notifications.MonthReviewNotificationScheduler>();
		if (scheduler is not null)
			await scheduler.SyncAsync();
		if (_recurringNotifications is not null)
			await _recurringNotifications.RescheduleNowAsync();
	}

	/// <summary>Preiserkennung (1.29) nach dem Sync, damit sie auf dem Stand der anderen Geräte rechnet.</summary>
	private async Task DetectPriceChangesAsync()
	{
		try
		{
			await _detectPriceChangesUseCase.ExecuteAsync();
		}
		catch (Exception ex)
		{
			_logger?.LogWarning(ex, "Preiserkennung fehlgeschlagen");
		}
	}

	/// <summary>False when local data may be behind the other devices (offline, paused).</summary>
	private async Task<bool> RunCloudSyncIfEnabledAsync()
	{
		try
		{
			return await _startCloudSyncUseCase.ExecuteAsync();
		}
		catch (Exception ex)
		{
			_logger?.LogError(ex, "Cloud-Sync bei App-Start/Resume fehlgeschlagen");
			return false;
		}
	}

	private async Task ProcessQuickExpenseInboxAsync()
	{
		if (_screenshotDemoMode)
			return;

		PublishWidgetSharedState();
		var saved = await _processQuickExpenseInboxUseCase.ExecuteAsync();
		if (saved > 0)
			_appEvents.NotifyDataChanged();
	}

	/// <summary>
	/// Copies locally saved presets into the App Group if the widget file is still missing.
	/// </summary>
	private async Task EnsureWidgetPresetsMirroredAsync()
	{
		if (_quickExpenseWidgetPresetStore is null)
			return;

		try
		{
			await _quickExpenseWidgetPresetStore.LoadAsync();
		}
		catch (Exception ex)
		{
			_logger?.LogDebug(ex, "Widget preset mirror/load skipped");
		}
	}

	private void PublishWidgetSharedState()
	{
		if (_screenshotDemoMode)
			return;

#if IOS
		try
		{
			AppGroupQuickExpenseInboxStore.PublishHasPro(
				_licenseService.HasFeature(AppFeature.QuickExpenseCapture));
			AppGroupQuickExpenseInboxStore.PublishPreferredLanguage(
				CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
			Platforms.iOS.WidgetTimelineReloader.ReloadAll();
		}
		catch (Exception ex)
		{
			_logger?.LogDebug(ex, "Could not publish widget App Group state");
		}
#endif
	}
}
