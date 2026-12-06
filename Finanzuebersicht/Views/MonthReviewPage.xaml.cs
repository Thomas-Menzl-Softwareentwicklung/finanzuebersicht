using Finanzuebersicht.Navigation;
using Finanzuebersicht.Resources.Strings;
using Finanzuebersicht.Services;
using Finanzuebersicht.ViewModels;
using Microsoft.Extensions.Logging;

namespace Finanzuebersicht.Views;

public partial class MonthReviewPage : BaseContentPage, IQueryAttributable
{
    private readonly ILogger<MonthReviewPage>? _logger;
    private bool _sharing;

    public MonthReviewPage(MonthReviewViewModel viewModel, ILogger<MonthReviewPage>? logger = null)
    {
        InitializeComponent();
        BindingContext = viewModel;
        _logger = logger;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (BindingContext is IApplyQueryAttributes vm)
            vm.ApplyQueryAttributes(query);
    }

    /// <summary>Renders the review section (not the buttons) to a PNG and opens the share sheet.</summary>
    private async void OnShareClicked(object? sender, EventArgs e)
    {
        if (_sharing || BindingContext is not MonthReviewViewModel vm)
            return;

        _sharing = true;
        try
        {
            var capture = await ShareContent.CaptureAsync();
            if (capture is null)
                throw new InvalidOperationException("CaptureAsync returned null.");

            var path = Path.Combine(FileSystem.CacheDirectory, $"Monatsrueckblick-{vm.Month:yyyy-MM}.png");
            await using (var image = await capture.OpenReadAsync(ScreenshotFormat.Png))
            await using (var file = File.Create(path))
                await image.CopyToAsync(file);

            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = vm.ShareTitle,
                File = new ShareFile(path, "image/png"),
                // iPad and Mac anchor the share popover at the button.
                PresentationSourceBounds = AbsoluteBounds(ShareButton)
            });
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "MonthReviewPage: sharing the review image failed");
            await DisplayAlertAsync(
                LocalizationResourceManager.Current[ResourceKeys.Err_Titel],
                LocalizationResourceManager.Current[ResourceKeys.Review_ShareError],
                LocalizationResourceManager.Current[ResourceKeys.Btn_OK]);
        }
        finally
        {
            _sharing = false;
        }
    }

    private static Rect AbsoluteBounds(VisualElement element)
    {
        double x = element.X, y = element.Y;
        for (var parent = element.Parent as VisualElement; parent is not null; parent = parent.Parent as VisualElement)
        {
            x += parent.X;
            y += parent.Y;
            if (parent is ScrollView scroll)
            {
                x -= scroll.ScrollX;
                y -= scroll.ScrollY;
            }
        }
        return new Rect(x, y, element.Width, element.Height);
    }
}
