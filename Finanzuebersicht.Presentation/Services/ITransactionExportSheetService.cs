using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Presentation.Services;

/// <summary>Shows the filter sheet of the CSV export; true when the user tapped „Exportieren“.</summary>
public interface ITransactionExportSheetService
{
    Task<bool> ShowAsync(TransactionExportViewModel viewModel);
}
