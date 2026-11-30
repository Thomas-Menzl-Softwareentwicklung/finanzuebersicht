using Finanzuebersicht.Helpers;
using Finanzuebersicht.Resources.Strings;
using Finanzuebersicht.Services;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Views;

public partial class RecurringTransactionsPage : BaseContentPage
{
    readonly CashflowViewModel? _cashflow;

    public RecurringTransactionsPage(RecurringTransactionsViewModel viewModel, CashflowViewModel cashflow)
    {
        InitializeComponent();
        BindingContext = viewModel;
        AttachDesktopToolbar(viewModel);

        if (DesktopChrome.IsDesktop)
        {
            // Mac "Planung": standing orders next to the 30-day cashflow outlook.
            _cashflow = cashflow;
            CashflowPane.BindingContext = cashflow;
            SetBinding(TitleProperty, new Binding($"[{ResourceKeys.Nav_Planung}]", source: LocalizationResourceManager.Current));
        }
        else
        {
            PlanungGrid.ColumnDefinitions[1].Width = 0;
        }
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        // Standing orders may have changed elsewhere; the outlook follows them.
        _cashflow?.LoadCashflowCommand.Execute(null);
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
