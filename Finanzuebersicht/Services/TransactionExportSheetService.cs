using Finanzuebersicht.Controls;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Resources.Strings;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Services;

/// <summary>Filter sheet of the CSV export (#64). „Exportieren“ only closes it; the export runs afterwards.</summary>
public sealed class TransactionExportSheetService(ICreateFormModalService createFormModalService)
    : ITransactionExportSheetService
{
    public Task<bool> ShowAsync(TransactionExportViewModel viewModel)
    {
        var loc = LocalizationResourceManager.Current;
        return createFormModalService.ShowAsync(
            viewModel.PageTitle,
            () => new TransactionExportFormView { BindingContext = viewModel },
            () => Task.FromResult(true),
            saveText: loc[ResourceKeys.Btn_Exportieren]);
    }
}
