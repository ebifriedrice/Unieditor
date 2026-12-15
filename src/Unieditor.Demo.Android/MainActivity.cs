using Android.App;
using Android.Content.PM;
using Avalonia.Android;

namespace Unieditor.Demo.Android;

[Activity(
    Label = "Unieditor",
    Theme = "@style/UnieditorTheme.NoActionBar",
    Icon = "@drawable/appicon",
    MainLauncher = true,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode)]
public class MainActivity : AvaloniaMainActivity
{
}
