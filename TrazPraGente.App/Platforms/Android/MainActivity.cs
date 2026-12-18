using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using TrazPraGente.App.Platforms.Android;
using TrazPraGente.App.Services;

namespace TrazPraGente.App;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
[IntentFilter(
    [Intent.ActionView],
    Categories = [Intent.CategoryDefault, Intent.CategoryBrowsable],
    DataScheme = "trazpragente",
    DataHost = "convite")]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        ProcessarDeepLink(Intent);
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        ProcessarDeepLink(intent);
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        GoogleSignInHelper.HandleActivityResult(requestCode, resultCode, data);
    }

    private static void ProcessarDeepLink(Intent? intent)
    {
        var uriString = intent?.DataString;
        if (string.IsNullOrWhiteSpace(uriString))
        {
            return;
        }

        var service = IPlatformApplication.Current?.Services.GetService<IPendingInviteService>();
        if (service is not null)
        {
            service.ProcessarUri(uriString);
        }
        else
        {
            new PendingInviteService().ProcessarUri(uriString);
        }
    }
}
