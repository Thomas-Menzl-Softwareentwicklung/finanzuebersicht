using Finanzuebersicht.Resources.Strings;
using Finanzuebersicht.ViewModels;

namespace Finanzuebersicht.Presentation.Services;

/// <summary>A Free-tier gate opens the Pro overview; without the service it falls back to a plain alert.</summary>
public static class ProGate
{
    public static Task ShowAsync(
        IProOverviewService? proOverview,
        IDialogService dialogService,
        ILocalizationService loc,
        ProOverviewRequest request)
    {
        if (proOverview is not null)
            return proOverview.ShowAsync(request);

        return dialogService.ShowAlertAsync(
            loc.GetString(ResourceKeys.Err_Titel),
            request.Reason ?? loc.GetString(ResourceKeys.Err_ProErforderlich),
            loc.GetString(ResourceKeys.Btn_OK));
    }
}
