using Foundation;
using TrazPraGente.App.Services;
using UIKit;

namespace TrazPraGente.App;

[Register("AppDelegate")]
public class AppDelegate : MauiUIApplicationDelegate
{
    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();

    public override bool OpenUrl(UIApplication application, NSUrl url, NSDictionary options)
    {
        if (!string.IsNullOrWhiteSpace(url?.AbsoluteString))
        {
            var service = IPlatformApplication.Current?.Services.GetService<IPendingInviteService>();
            if (service is not null)
            {
                service.ProcessarUri(url.AbsoluteString);
            }
            else
            {
                new PendingInviteService().ProcessarUri(url.AbsoluteString);
            }
        }

        return base.OpenUrl(application, url, options);
    }
}
