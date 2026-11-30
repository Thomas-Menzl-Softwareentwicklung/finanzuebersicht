using Finanzuebersicht.Helpers;
using Finanzuebersicht.Resources.Strings;
using Finanzuebersicht.Services;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Views;

public partial class RecurringTransactionsPage : BaseContentPage
{
    const string SegmentPreferenceKey = "planung.segment.cashflow";

    readonly CashflowViewModel _cashflow;

    public RecurringTransactionsPage(RecurringTransactionsViewModel viewModel, CashflowViewModel cashflow)
    {
        InitializeComponent();
        BindingContext = viewModel;
        AttachDesktopToolbar(viewModel);

        // "Planung": standing orders and the 30-day cashflow outlook.
        _cashflow = cashflow;
        CashflowPane.BindingContext = cashflow;

        if (!DesktopChrome.IsDesktop)
        {
            // iPhone/iPad: one column, switched by the segment at the top.
            PlanungGrid.ColumnDefinitions[1].Width = 0;
            PlanungGrid.ColumnSpacing = 0;
            Grid.SetColumn(CashflowPane, 0);
            CashflowPane.WidthRequest = -1;
            PlanungSegment.IsVisible = true;
            ShowSegment(Preferences.Default.Get(SegmentPreferenceKey, false));
        }
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        // Standing orders may have changed elsewhere; the outlook follows them.
        _cashflow.LoadCashflowCommand.Execute(null);
    }

    void OnSegmentDauerauftraegeClicked(object? sender, EventArgs e) => ShowSegment(cashflow: false);

    void OnSegmentCashflowClicked(object? sender, EventArgs e) => ShowSegment(cashflow: true);

    void ShowSegment(bool cashflow)
    {
        DauerauftraegePane.IsVisible = !cashflow;
        CashflowPane.IsVisible = cashflow;
        StyleSegment(SegmentDauerauftraege, selected: !cashflow);
        StyleSegment(SegmentCashflow, selected: cashflow);
        Preferences.Default.Set(SegmentPreferenceKey, cashflow);
    }

    static void StyleSegment(Button button, bool selected)
    {
        if (selected)
            button.SetAppThemeColor(BackgroundColorProperty, ResourceColor("CardBackground"), ResourceColor("Gray700"));
        else
            button.BackgroundColor = Colors.Transparent;
        button.FontAttributes = selected ? FontAttributes.Bold : FontAttributes.None;
        SemanticProperties.SetDescription(button, selected
            ? $"{button.Text}, {LocalizationResourceManager.Current[ResourceKeys.A11y_Ausgewaehlt]}"
            : button.Text);
    }

    static Color ResourceColor(string key) =>
        Microsoft.Maui.Controls.Application.Current?.Resources.TryGetValue(key, out var value) == true && value is Color color
            ? color
            : Colors.Transparent;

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
