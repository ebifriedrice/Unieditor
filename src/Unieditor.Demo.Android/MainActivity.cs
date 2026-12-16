using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Android.Views.InputMethods;
using Avalonia.Android;
using Unieditor.Avalonia.Input;

namespace Unieditor.Demo.Android;

[Activity(
    Label = "Unieditor",
    Theme = "@style/UnieditorTheme.NoActionBar",
    Icon = "@drawable/appicon",
    MainLauncher = true,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode)]
public class MainActivity : AvaloniaMainActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        KeyboardDismissal.HidePlatformKeyboard = HideSoftKeyboard;
    }

    private void HideSoftKeyboard()
    {
        var manager = (InputMethodManager?)GetSystemService(InputMethodService);
        var token = CurrentFocus?.WindowToken ?? Window?.DecorView?.WindowToken;
        if (manager is not null && token is not null)
        {
            manager.HideSoftInputFromWindow(token, HideSoftInputFlags.None);
        }
    }
}
