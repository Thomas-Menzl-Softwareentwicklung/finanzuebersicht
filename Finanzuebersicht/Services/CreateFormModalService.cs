using Finanzuebersicht.Controls;
using Finanzuebersicht.Helpers;
using Finanzuebersicht.Resources.Strings;

namespace Finanzuebersicht.Services;

/// <summary>
/// Modal create-form host modeled on <see cref="QuickExpenseCaptureSheetService"/> —
/// plain ContentPage as iOS page sheet (content-height detent when possible) or
/// Mac Catalyst centered form dialog (#353), no Toolkit Popup, no NavigationPage wrapper.
/// </summary>
public sealed class CreateFormModalService : ICreateFormModalService
{
#if WINDOWS
    internal const double WindowsFormWidth = 480;

#endif
    public async Task<bool> ShowAsync(
        string title,
        Func<View> formContentFactory,
        Func<Task<bool>> trySaveAsync,
        string? cancelText = null,
        string? saveText = null)
    {
        var navigation = Shell.Current?.Navigation;
        if (navigation is null)
            return false;

        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var settled = 0;

        void Complete(bool saved)
        {
            if (Interlocked.Exchange(ref settled, 1) == 0)
                tcs.TrySetResult(saved);
        }

        var loc = LocalizationResourceManager.Current;
        cancelText ??= loc[ResourceKeys.Btn_Abbrechen];
        saveText ??= loc[ResourceKeys.Btn_Speichern];

        var cancelButton = new Button
        {
            Text = cancelText,
            Command = new Command(async () =>
            {
                Complete(false);
                if (navigation.ModalStack.Count > 0)
                    await navigation.PopModalAsync();
            })
        };

        var saveButton = new Button
        {
            Text = saveText,
            Command = new Command(async () =>
            {
                try
                {
                    if (!await trySaveAsync())
                        return;

                    Complete(true);
                    if (navigation.ModalStack.Count > 0)
                        await navigation.PopModalAsync();
                }
                catch (Exception ex)
                {
                    if (Shell.Current is not null)
                    {
                        await Shell.Current.DisplayAlertAsync(
                            loc[ResourceKeys.Err_Titel],
                            ex.Message,
                            loc[ResourceKeys.Btn_OK]);
                    }
                }
            })
        };

        // Defer form construction until the page is in the visual tree — synchronous
        // FormContent assignment during init has deadlocked on Mac Catalyst / UIScene.
        var formHost = new ContentView();
        var initialTexts = new Dictionary<InputView, string>();
        void AssignForm()
        {
            if (formHost.Content is not null)
                return;
            formHost.Content = formContentFactory();
            foreach (var input in Inputs(formHost))
                initialTexts[input] = input.Text ?? string.Empty;
            // Next turn so the Entry is in the visual tree (Catalyst Focus is flaky otherwise).
            MainThread.BeginInvokeOnMainThread(() => FormFocusHelper.TryFocusFirstInput(formHost));
        }

        formHost.Loaded += (_, _) => AssignForm();
        formHost.HandlerChanged += (_, _) =>
        {
            if (formHost.Handler is not null)
                AssignForm();
        };

        var buttonRow = new Grid
        {
            ColumnDefinitions = new ColumnDefinitionCollection
            {
                new(GridLength.Star),
                new(GridLength.Star)
            },
            ColumnSpacing = 10,
            Children = { cancelButton, saveButton }
        };
        Grid.SetColumn(saveButton, 1);

        // Grabber is iPhone sheet chrome only — Mac uses a centered FormSheet dialog (#353).
        View? grabber = DesktopChrome.IsDesktop
            ? null
            : new BoxView
            {
                WidthRequest = 36,
                HeightRequest = 5,
                CornerRadius = 2.5,
                HorizontalOptions = LayoutOptions.Center,
                Color = Colors.Gray.WithAlpha(0.45f),
                Margin = new Thickness(0, 4, 0, 4)
            };

        var sheetBody = new VerticalStackLayout
        {
            Padding = new Thickness(20, DesktopChrome.IsDesktop ? 16 : 8, 20, 20),
            Spacing = 16
        };
        if (grabber is not null)
            sheetBody.Children.Add(grabber);
        sheetBody.Children.Add(new Label
        {
            Text = title,
            FontSize = 20,
            FontAttributes = FontAttributes.Bold
        });
        sheetBody.Children.Add(formHost);
        sheetBody.Children.Add(buttonRow);

        var page = new FormPage
        {
            Title = title,
            Content = new ScrollView
            {
                Content = sheetBody
            }
        };

#if IOS || MACCATALYST
        CreateFormSheetPresentation.PreferPageSheet(page);
        CreateFormSheetPresentation.AttachFittingDetents(page, sheetBody);
#elif WINDOWS
        // Modal pages fill the whole window on Windows; keep the form as narrow as the Mac dialog.
        sheetBody.MaximumWidthRequest = WindowsFormWidth;
#endif

        // Android back button or gesture: ask before typed input is lost.
        page.BackRequested = async () =>
        {
            if (HasInput(formHost, initialTexts) && !await page.DisplayAlertAsync(
                    loc[ResourceKeys.Dlg_EingabenVerwerfen],
                    loc[ResourceKeys.Dlg_EingabenVerwerfenHinweis],
                    loc[ResourceKeys.Btn_Verwerfen],
                    loc[ResourceKeys.Btn_WeiterBearbeiten]))
                return;

            if (Volatile.Read(ref settled) == 0 && navigation.ModalStack.Count > 0 && navigation.ModalStack[^1] == page)
                await navigation.PopModalAsync();
        };

        page.Disappearing += (_, _) =>
        {
            // MAUI also sends Disappearing when another modal (the Pro overview) covers this one;
            // the form is still open then. A real pop removes the page from ModalStack first.
            if (navigation.ModalStack.Contains(page))
                return;
            Complete(false);
        };

        IDisposable? dismissRegistration = null;
        if (DesktopChrome.IsDesktop)
        {
            dismissRegistration = DesktopMenuBridge.DismissHandlers.Push(async () =>
            {
                if (Volatile.Read(ref settled) != 0)
                    return;
                Complete(false);
                if (navigation.ModalStack.Count > 0 && navigation.ModalStack[^1] == page)
                    await navigation.PopModalAsync();
            });
        }

        try
        {
            await MainThread.InvokeOnMainThreadAsync(async () =>
                await navigation.PushModalAsync(page, animated: true));
        }
        catch (Exception ex)
        {
            Complete(false);
            dismissRegistration?.Dispose();
            if (Shell.Current is not null)
            {
                await Shell.Current.DisplayAlertAsync(
                    loc[ResourceKeys.Err_Titel],
                    ex.Message,
                    loc[ResourceKeys.Btn_OK]);
            }

            return false;
        }

        try
        {
            return await tcs.Task;
        }
        finally
        {
            dismissRegistration?.Dispose();
        }
    }

    private static IEnumerable<InputView> Inputs(IVisualTreeElement root) =>
        root.GetVisualTreeDescendants().OfType<InputView>();

    /// <summary>Inputs that appear later (e.g. behind a switch) count as empty at the start.</summary>
    private static bool HasInput(IVisualTreeElement root, Dictionary<InputView, string> initialTexts) =>
        Inputs(root).Any(input => (input.Text ?? string.Empty) != initialTexts.GetValueOrDefault(input, string.Empty));

    private sealed partial class FormPage : ContentPage
    {
        private bool _asking;

        public Func<Task>? BackRequested { get; set; }

#if ANDROID
        public FormPage() => Loaded += (_, _) =>
        {
            // The modal has its own window, which starts with white status bar icons also on a light page.
            var dialogWindow = (Platform.CurrentActivity as AndroidX.Fragment.App.FragmentActivity)?
                .SupportFragmentManager.Fragments
                .OfType<AndroidX.Fragment.App.DialogFragment>()
                .LastOrDefault()?.Dialog?.Window;
            if (dialogWindow is not null
                && AndroidX.Core.View.WindowCompat.GetInsetsController(dialogWindow, dialogWindow.DecorView) is { } controller)
                controller.AppearanceLightStatusBars =
                    Microsoft.Maui.Controls.Application.Current?.RequestedTheme != AppTheme.Dark;
        };
#endif

        protected override bool OnBackButtonPressed()
        {
            if (BackRequested is null)
                return base.OnBackButtonPressed();
            if (!_asking)
                _ = AskAsync(BackRequested);
            return true;
        }

        private async Task AskAsync(Func<Task> backRequested)
        {
            _asking = true;
            try
            {
                await backRequested();
            }
            finally
            {
                _asking = false;
            }
        }
    }
}
