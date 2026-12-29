using Finanzuebersicht.Controls;
using Finanzuebersicht.Helpers;
using Finanzuebersicht.Navigation;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Resources.Strings;
using Finanzuebersicht.Services;
using Finanzuebersicht.ViewModels;
using Finanzuebersicht.Views;
using Microsoft.Extensions.DependencyInjection;

namespace Finanzuebersicht;

public partial class AppShell : Shell
{
	IAppEvents? _appEvents;
	bool _desktopLanguageHooked;
	SidebarViewModel? _sidebar;

	public AppShell()
	{
		InitializeComponent();
#if ANDROID
		ApplyAndroidAppBarColors();
#endif

		Routing.RegisterRoute(Routes.TransactionDetail, typeof(TransactionDetailPage));
		Routing.RegisterRoute(Routes.TransferDetail, typeof(TransferDetailPage));
		Routing.RegisterRoute(Routes.RecurringTransactionDetail, typeof(RecurringTransactionDetailPage));
		Routing.RegisterRoute(Routes.CategoryDetail, typeof(CategoryDetailPage));
		Routing.RegisterRoute(Routes.AccountDetail, typeof(AccountDetailPage));
		Routing.RegisterRoute(Routes.RecurringInstanceShift, typeof(RecurringInstanceShiftPage));
		Routing.RegisterRoute(Routes.Settings, typeof(SettingsPage));
		Routing.RegisterRoute(Routes.SettingsAppLock, typeof(SettingsAppLockPage));
		Routing.RegisterRoute(Routes.SettingsData, typeof(SettingsDataPage));
		Routing.RegisterRoute(Routes.SettingsPurchases, typeof(SettingsPurchasesPage));
		Routing.RegisterRoute(Routes.SettingsWidgets, typeof(SettingsWidgetsPage));
		Routing.RegisterRoute(Routes.SettingsAbout, typeof(SettingsAboutPage));
		Routing.RegisterRoute(Routes.SettingsNotifications, typeof(SettingsNotificationsPage));
		Routing.RegisterRoute(Routes.MonthReview, typeof(MonthReviewPage));
		Routing.RegisterRoute(Routes.BackupList, typeof(BackupListPage));
		Routing.RegisterRoute(Routes.ImportPreview, typeof(ImportPreviewPage));
		Routing.RegisterRoute(Routes.ImportMapping, typeof(ImportMappingPage));
		Routing.RegisterRoute(Routes.Cashflow, typeof(CashflowPage));
		Routing.RegisterRoute(Routes.SparZielDetail, typeof(SparZielDetailPage));
		Routing.RegisterRoute(Routes.Onboarding, typeof(OnboardingPage));
		Routing.RegisterRoute(Routes.QuickExpenseCapture, typeof(QuickExpenseCapturePage));

		if (DesktopChrome.IsWideLayout)
		{
			// Mac/iPad sidebar (#354): Shell flyout stays open as sidebar, tab bar hidden.
			// The menu bridge below is only used on the Mac; on iPad it stays idle.
			// Content is our own SidebarView (set once services are available). "Gehe zu" + ⌘1–⌘5 stay.
			FlyoutBehavior = FlyoutBehavior.Locked;
			if (Items.Count > 0)
				Shell.SetTabBarIsVisible(Items[0], false);
			RebuildGoToItems();
			DesktopMenuBridge.GoToRouteAsync = GoToTabAsync;
			DesktopMenuBridge.OpenSettingsHandler = () => _ = OpenSettingsAsync();
			DesktopMenuBridge.ToggleSidebarHandler = () => _sidebar?.ToggleCompactCommand.Execute(null);
			DesktopMenuBridge.FocusSearchHandler = FocusTransactionsSearch;
			Navigated += OnShellNavigated;
			HandlerChanged += OnDesktopHandlerChanged;
			if (DesktopChrome.IsTablet)
				DeviceDisplay.Current.MainDisplayInfoChanged += OnTabletDisplayChanged;
#if MACCATALYST
			Platforms.MacCatalyst.MacMenuBar.RequestRebuild();
#endif
		}
	}

#if ANDROID
	/// <summary>Without explicit colors, Shell on Android paints a dark blue-grey app bar with black icons.</summary>
	void ApplyAndroidAppBarColors()
	{
		SetThemeColor(Shell.BackgroundColorProperty, "PageBackground");
		SetThemeColor(Shell.ForegroundColorProperty, "Primary");
		SetThemeColor(Shell.TitleColorProperty, "TextPrimary");

		void SetThemeColor(BindableProperty property, string key)
		{
			var resources = Microsoft.Maui.Controls.Application.Current!.Resources;
			this.SetAppThemeColor(property, (Color)resources[key], (Color)resources[key + "Dark"]);
		}
	}
#endif

	protected override void OnNavigating(ShellNavigatingEventArgs args)
	{
		base.OnNavigating(args);
		if (App.Current is App app && !app.AppLockCanAccessContent && args.CanCancel)
			args.Cancel();
	}

	void OnDesktopHandlerChanged(object? sender, EventArgs e)
	{
		if (_desktopLanguageHooked || Handler?.MauiContext?.Services is null)
			return;

		_appEvents = Handler.MauiContext.Services.GetService<IAppEvents>();
		if (_appEvents is null)
			return;

		_desktopLanguageHooked = true;
		_appEvents.LanguageChanged += OnDesktopLanguageChanged;

		_sidebar = Handler.MauiContext.Services.GetService<SidebarViewModel>();
		if (_sidebar is null)
			return;

		FlyoutContent = new SidebarView { BindingContext = _sidebar };
		_sidebar.IsCompact = DesktopChrome.IsTablet
			? IsPortrait
			: Preferences.Default.Get(SidebarCompactKey, false);
		ApplySidebarWidth();
		_sidebar.PropertyChanged += OnSidebarPropertyChanged;
		_sidebar.UpdateCurrentLocation(CurrentState?.Location?.ToString());
		_appEvents.DataChanged += OnSidebarDataChanged;
		_appEvents.CurrencyChanged += OnSidebarDataChanged;
		_ = _sidebar.LoadAsync();
	}

	const string SidebarCompactKey = "sidebar.compact";
	const double SidebarWidth = 250;
	const double SidebarCompactWidth = 64;

	void OnSidebarPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
	{
		if (e.PropertyName != nameof(SidebarViewModel.IsCompact) || _sidebar is null)
			return;
		// iPad follows the orientation instead of a stored choice.
		if (!DesktopChrome.IsTablet)
			Preferences.Default.Set(SidebarCompactKey, _sidebar.IsCompact);
		ApplySidebarWidth();
	}

	// The Shell's own size does not reliably change on rotation, the display orientation does.
	static bool IsPortrait => DeviceDisplay.Current.MainDisplayInfo.Orientation == DisplayOrientation.Portrait;

	/// <summary>
	/// iPad: icons-only sidebar in portrait so the table and inspector keep enough room,
	/// full sidebar in landscape. The arrow still toggles it until the next rotation.
	/// </summary>
	void OnTabletDisplayChanged(object? sender, DisplayInfoChangedEventArgs e)
	{
		if (_sidebar is not { } sidebar)
			return;
		var portrait = e.DisplayInfo.Orientation == DisplayOrientation.Portrait;
		MainThread.BeginInvokeOnMainThread(() => sidebar.IsCompact = portrait);
	}

	void ApplySidebarWidth() =>
		FlyoutWidth = _sidebar?.IsCompact == true ? SidebarCompactWidth : SidebarWidth;

	void OnSidebarDataChanged()
	{
		if (_sidebar is { } sidebar)
			MainThread.BeginInvokeOnMainThread(() => _ = sidebar.LoadAsync());
	}

	void OnDesktopLanguageChanged()
	{
		RebuildGoToItems();
		_sidebar?.RefreshTitles();
		if (CurrentPage is Page page)
			DesktopChrome.RefreshPageActions(page);
#if MACCATALYST
		Platforms.MacCatalyst.MacMenuBar.RequestRebuild();
#endif
	}

	static void RebuildGoToItems()
	{
		var loc = LocalizationResourceManager.Current;
		DesktopMenuBridge.GoToItems = new DesktopMenuBridge.GoToItem[]
		{
			new("finanz.goto.dashboard", loc[ResourceKeys.Nav_Dashboard], "1", "//DashboardPage"),
			new("finanz.goto.transactions", loc[ResourceKeys.Nav_Transaktionen], "2", "//TransactionsPage"),
			new("finanz.goto.recurring", loc[ResourceKeys.Nav_Planung], "3", "//RecurringTransactionsPage"),
			new("finanz.goto.management", loc[ResourceKeys.Nav_Verwaltung], "4", "//CategoriesPage"),
			new("finanz.goto.savings", loc[ResourceKeys.Nav_SparZiele], "5", "//SparZielePage"),
		};
	}

	void OnShellNavigated(object? sender, ShellNavigatedEventArgs e)
	{
		_sidebar?.UpdateCurrentLocation(e.Current?.Location?.ToString());
		if (CurrentPage is Page page)
			DesktopChrome.PublishPageActions(page);
	}

	/// <summary>Push the visible page's toolbar actions into the native macOS menu bar.</summary>
	public void SyncActionsMenu(string title, DesktopChrome.DesktopAction[] actions)
	{
		if (!DesktopChrome.IsDesktop)
			return;

		var items = new List<DesktopMenuBridge.Item>(actions.Length);
		for (var i = 0; i < actions.Length; i++)
		{
			var action = actions[i];
			var command = action.Command;
			items.Add(new DesktopMenuBridge.Item(
				Id: $"finanz.action.{i}",
				Title: action.Text,
				Key: action.AcceleratorKey,
				Execute: () =>
				{
					if (App.Current is App app && !app.AppLockCanAccessContent)
						return;
					if (command?.CanExecute(null) == true)
						command.Execute(null);
				}));
		}

		DesktopMenuBridge.SetActions(items);
	}

	private async void OnSettingsClicked(object? sender, EventArgs e) =>
		await OpenSettingsAsync();

	static async Task OpenSettingsAsync()
	{
		if (App.Current is App app && !app.AppLockCanAccessContent)
			return;
		var route = SettingsNavigation.RouteToOpenSettings(Shell.Current.CurrentState.Location.ToString());
		if (route is not null)
			await Shell.Current.GoToAsync(route);
	}

	static async Task GoToTabAsync(string route)
	{
		if (App.Current is App app && !app.AppLockCanAccessContent)
			return;
		if (Shell.Current is null || string.IsNullOrWhiteSpace(route))
			return;
		await Shell.Current.GoToAsync(route);
	}

	static void FocusTransactionsSearch()
	{
		_ = FocusTransactionsSearchAsync();
	}

	static async Task FocusTransactionsSearchAsync()
	{
		if (App.Current is App app && !app.AppLockCanAccessContent)
			return;
		if (Shell.Current is null)
			return;

		// Categories/accounts, standing orders and savings goals search their own list (#395).
		if (Shell.Current.CurrentPage is ISearchablePage searchable && searchable.FocusListSearch())
			return;

		var location = Shell.Current.CurrentState.Location.ToString();
		if (!location.Contains("TransactionsPage", StringComparison.Ordinal))
			await Shell.Current.GoToAsync("//TransactionsPage");

		// Shell/page may not be ready on the first tick after navigation.
		for (var attempt = 0; attempt < 8; attempt++)
		{
			await Task.Delay(50);
			if (Shell.Current?.CurrentPage is TransactionsPage page)
			{
				page.FocusSearchBar();
				return;
			}
		}
	}
}
