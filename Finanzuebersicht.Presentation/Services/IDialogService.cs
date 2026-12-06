namespace Finanzuebersicht.Presentation.Services;

public interface IDialogService
{
    Task ShowAlertAsync(string title, string message, string cancel);
    Task<bool> ShowConfirmationAsync(string title, string message, string accept, string cancel);
    Task<string?> ShowPromptAsync(string title, string message, string accept, string cancel, string initialValue);

    /// <summary>Shows a list of options; returns the picked option text, the cancel text, or null.</summary>
    Task<string?> ShowActionSheetAsync(string title, string cancel, params string[] options);
}
