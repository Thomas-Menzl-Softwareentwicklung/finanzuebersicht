using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Presentation.Services;

/// <summary>
/// Filter sheet of the CSV export. „Exportieren“ runs <paramref name="tryExportAsync"/> while the sheet
/// is open; it closes when that returns true.
/// </summary>
public interface ITransactionExportSheetService
{
    Task<bool> ShowAsync(TransactionExportViewModel viewModel, Func<Task<bool>> tryExportAsync);
}
