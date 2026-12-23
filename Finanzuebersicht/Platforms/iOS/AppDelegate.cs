using Foundation;

namespace Finanzuebersicht;

[Register("AppDelegate")]
public class AppDelegate : MauiUIApplicationDelegate
{
	protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();

	public override bool FinishedLaunching(UIKit.UIApplication application, NSDictionary? launchOptions)
	{
		// Before launch completes, so a tap that cold-starts the app still reaches the delegate.
		Finanzuebersicht.Services.Notifications.AppleNotificationCenterDelegate.Install();
		return base.FinishedLaunching(application, launchOptions);
	}
}
