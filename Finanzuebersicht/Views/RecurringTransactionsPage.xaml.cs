using CommunityToolkit.Maui.Core;
using Finanzuebersicht.Helpers;
using Finanzuebersicht.Resources.Strings;
using Finanzuebersicht.Services;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Views;

public partial class RecurringTransactionsPage : BaseContentPage, ISearchablePage
{
    /// <summary>Only the standing-orders segment has a search; Fixkosten/Cashflow fall back to the transaction search.</summary>
    public bool FocusListSearch()
    {
        if (_segment != PlanungSegmentKind.Dauerauftraege)
            return false;
        ListSearchFocus.Focus(ListSearchBar);
        return true;
    }

    protected override void OnDisappearing()
    {
        if (ListSearchBar is not null)
            ListSearchFocus.Dismiss(ListSearchBar);
        base.OnDisappearing();
    }

    /// <summary>Same order as the segments in the XAML.</summary>
    enum PlanungSegmentKind
    {
        Dauerauftraege,
        Fixkosten,
        Cashflow
    }

    const string SegmentPreferenceKey = "planung.segment";
    const string LegacyCashflowPreferenceKey = "planung.segment.cashflow";

    /// <summary>Width of the 30-day outlook next to the standing orders (Mac, Windows, iPad).</summary>
    const double OutlookColumnWidth = 400;

    readonly CashflowViewModel _cashflow;
    readonly FixedCostsViewModel _fixedCosts;
    PlanungSegmentKind _segment;

    public RecurringTransactionsPage(
        RecurringTransactionsViewModel viewModel,
        CashflowViewModel cashflow,
        FixedCostsViewModel fixedCosts)
    {
        InitializeComponent();
        BindingContext = viewModel;
        AttachDesktopToolbar(viewModel);
        ListSearchFocus.AttachKeyboardDismiss(ListSearchBar, DauerauftraegeList);

        // "Planung": standing orders, fixed costs and the 30-day cashflow outlook.
        _cashflow = cashflow;
        _fixedCosts = fixedCosts;
        CashflowPane.BindingContext = cashflow;
        FixkostenPane.BindingContext = fixedCosts;

        if (!DesktopChrome.IsWideLayout)
        {
            // iPhone: one column; the outlook lives there too.
            CollapseRightColumn();
        }

        ShowSegment(LoadSegmentPreference(), persist: false);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        // Standing orders may have changed elsewhere; outlook and fixed costs follow them.
        _cashflow.LoadCashflowCommand.Execute(null);
        _fixedCosts.LoadCommand.Execute(null);
    }

    void OnSegmentSelectionChanged(object? sender, SegmentedControlSelectionChangedEventArgs e)
    {
        // ShowSegment itself moves the selection too; only a tap differs from the shown segment.
        if (e.SelectedIndex >= 0 && e.SelectedIndex != (int)_segment)
            ShowSegment((PlanungSegmentKind)e.SelectedIndex);
    }

    void ShowSegment(PlanungSegmentKind segment, bool persist = true)
    {
        var changed = segment != _segment;
        _segment = segment;
        DauerauftraegePane.IsVisible = segment == PlanungSegmentKind.Dauerauftraege;
        FixkostenPane.IsVisible = segment == PlanungSegmentKind.Fixkosten;

        if (DesktopChrome.IsWideLayout)
        {
            // Mac/iPad: the outlook stays on the right next to standing orders and fixed costs.
            // Chosen on its own it moves into the main column and the right column folds away.
            if (segment == PlanungSegmentKind.Cashflow)
            {
                CollapseRightColumn();
            }
            else
            {
                // Fixed, not Auto: Windows sized an Auto column by the header and cut the outlook off.
                PlanungGrid.ColumnDefinitions[1].Width = OutlookColumnWidth;
                PlanungGrid.ColumnSpacing = 20;
                Grid.SetColumn(CashflowPane, 1);
            }
            CashflowHeader.IsVisible = segment != PlanungSegmentKind.Cashflow;
            CashflowPane.IsVisible = true;
        }
        else
        {
            CashflowPane.IsVisible = segment == PlanungSegmentKind.Cashflow;
        }

        PlanungSegment.SelectedIndex = (int)segment;

        // Toggled or deleted standing orders change the fixed costs; refresh when switching there.
        if (changed && persist && segment == PlanungSegmentKind.Fixkosten)
            _fixedCosts.LoadCommand.Execute(null);

        if (persist)
            Preferences.Default.Set(SegmentPreferenceKey, segment.ToString());
    }

    internal void ShowForScreenshot(bool fixedCosts) =>
        ShowSegment(fixedCosts ? PlanungSegmentKind.Fixkosten : PlanungSegmentKind.Dauerauftraege, persist: false);

    void CollapseRightColumn()
    {
        PlanungGrid.ColumnDefinitions[1].Width = 0;
        PlanungGrid.ColumnSpacing = 0;
        Grid.SetColumn(CashflowPane, 0);
    }

    static PlanungSegmentKind LoadSegmentPreference()
    {
        if (Enum.TryParse(Preferences.Default.Get(SegmentPreferenceKey, string.Empty), out PlanungSegmentKind stored))
            return stored;
        // Before 1.28 the phone segment remembered only "cashflow or not".
        return Preferences.Default.Get(LegacyCashflowPreferenceKey, false)
            ? PlanungSegmentKind.Cashflow
            : PlanungSegmentKind.Dauerauftraege;
    }

    void AttachDesktopToolbar(RecurringTransactionsViewModel viewModel)
    {
        DesktopChrome.AttachPageActions(this, () =>
        {
            var loc = LocalizationResourceManager.Current;
            return (
                loc[ResourceKeys.Menu_Aktionen],
                [
                    new DesktopChrome.DesktopAction(loc[ResourceKeys.Btn_Aktualisieren], viewModel.LoadDauerauftraegeCommand, "R"),
                    new DesktopChrome.DesktopAction(loc[ResourceKeys.Btn_Hinzufuegen], viewModel.GoToDetailCommand, "N")
                ]);
        });
    }
}
