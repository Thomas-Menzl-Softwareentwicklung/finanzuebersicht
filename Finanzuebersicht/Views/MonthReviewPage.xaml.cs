using Finanzuebersicht.Navigation;
using Finanzuebersicht.Presentation.Services.AppReview;
using Finanzuebersicht.Resources.Strings;
using Finanzuebersicht.Services;
using Finanzuebersicht.ViewModels;
using Microsoft.Extensions.Logging;

namespace Finanzuebersicht.Views;

public partial class MonthReviewPage : BaseContentPage, IQueryAttributable
{
    private readonly ILogger<MonthReviewPage>? _logger;
    private readonly AppReviewCoordinator _appReview;
    private bool _sharing;

    public MonthReviewPage(MonthReviewViewModel viewModel, AppReviewCoordinator appReview, ILogger<MonthReviewPage>? logger = null)
    {
        InitializeComponent();
        BindingContext = viewModel;
        _appReview = appReview;
        _logger = logger;
    }

    protected override async void OnDisappearing()
    {
        base.OnDisappearing();
        if (!_appReview.IsAvailable || BindingContext is not MonthReviewViewModel { HasData: true })
            return;

        try
        {
            // Ask only when the user is back on the dashboard and has not started anything else.
            await Task.Delay(TimeSpan.FromSeconds(1.5));
            if (Shell.Current is { CurrentPage: DashboardPage } shell
                && shell.Navigation.ModalStack.Count == 0
                && Microsoft.Maui.Controls.Application.Current is App { AppLockCanAccessContent: true })
                await _appReview.TryRequestAsync();
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "MonthReviewPage: rating request failed");
        }
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (BindingContext is IApplyQueryAttributes vm)
            vm.ApplyQueryAttributes(query);
    }

    /// <summary>The store image shows "Aufgefallen", which sits below the fold on iPhone and Mac.</summary>
    internal Task ScrollToEndForScreenshotAsync() =>
        ReviewScroll.ScrollToAsync(0, Math.Max(0, ReviewScroll.ContentSize.Height - ReviewScroll.Height), animated: false);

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
