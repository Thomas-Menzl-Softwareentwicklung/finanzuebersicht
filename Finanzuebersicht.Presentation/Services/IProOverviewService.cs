using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Presentation.Services;

/// <summary>Shows the Pro overview sheet; completes when the sheet is closed.</summary>
public interface IProOverviewService
{
    Task ShowAsync(ProOverviewRequest request);
}
