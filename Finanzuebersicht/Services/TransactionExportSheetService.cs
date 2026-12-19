using Finanzuebersicht.Controls;
using Finanzuebersicht.Presentation.Services;
using Finanzuebersicht.Resources.Strings;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Services;

/// <summary>Filter sheet of the CSV export (#64). „Exportieren“ exports and saves while the sheet is open.</summary>
public sealed class TransactionExportSheetService(ICreateFormModalService createFormModalService)
    : ITransactionExportSheetService
{
    public Task<bool> ShowAsync(TransactionExportViewModel viewModel, Func<Task<bool>> tryExportAsync)
    {
        var loc = LocalizationResourceManager.Current;
        return createFormModalService.ShowAsync(
            viewModel.PageTitle,
            () => new TransactionExportFormView { BindingContext = viewModel },
            tryExportAsync,
            saveText: loc[ResourceKeys.Btn_Exportieren]);
    }
}
