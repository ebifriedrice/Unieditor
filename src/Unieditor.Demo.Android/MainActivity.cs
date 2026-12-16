using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Runtime;
using Android.Views;
using Android.Views.InputMethods;
using Android.Window;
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
    private IOnBackInvokedCallback? _backInvokedCallback;
    private bool _backConsumedThisEvent;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        KeyboardDismissal.HidePlatformKeyboard = HideSoftKeyboard;
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            BackRequested += OnBackRequested;
            _backInvokedCallback = new SystemBackCallback(OnSystemBackInvoked);
            OnBackInvokedDispatcher.RegisterOnBackInvokedCallback(
                IOnBackInvokedDispatcher.PriorityDefault,
                _backInvokedCallback);
        }
    }

    protected override void OnDestroy()
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(33) && _backInvokedCallback is not null)
        {
            OnBackInvokedDispatcher.UnregisterOnBackInvokedCallback(_backInvokedCallback);
            _backInvokedCallback.Dispose();
            _backInvokedCallback = null;
        }

        BackRequested -= OnBackRequested;
        KeyboardDismissal.HidePlatformKeyboard = null;
        base.OnDestroy();
    }

#pragma warning disable CA1416 // AvaloniaActivity.OnBackPressed carries a 24.0 support floor; the legacy fallback is fine on API 23.
#pragma warning disable CA1422 // OnBackPressed is obsolete on API 33+; this override is the pre-33 fallback path.
    public override void OnBackPressed()
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            base.OnBackPressed();
            return;
        }

        if (PlatformBackDispatcher.HandleBack())
        {
            return;
        }

        base.OnBackPressed();
    }
#pragma warning restore CA1422
#pragma warning restore CA1416

    private void OnBackRequested(object? sender, AndroidBackRequestedEventArgs e)
    {
        if (_backConsumedThisEvent)
        {
            e.Handled = true;
            return;
        }

        if (PlatformBackDispatcher.HandleBack())
        {
            MarkBackConsumed();
            e.Handled = true;
        }
    }

    private void OnSystemBackInvoked()
    {
        if (_backConsumedThisEvent)
        {
            return;
        }

        if (PlatformBackDispatcher.HandleBack())
        {
            MarkBackConsumed();
            return;
        }

        Finish();
    }

    private void MarkBackConsumed()
    {
        _backConsumedThisEvent = true;
        global::Avalonia.Threading.Dispatcher.UIThread.Post(() => _backConsumedThisEvent = false);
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

    private class SystemBackCallback : Java.Lang.Object, IOnBackInvokedCallback
    {
        private readonly Action _onBackInvoked;

        public SystemBackCallback(Action onBackInvoked)
        {
            _onBackInvoked = onBackInvoked;
        }

        protected SystemBackCallback(IntPtr handle, JniHandleOwnership transfer)
            : base(handle, transfer)
        {
            _onBackInvoked = static () => { };
        }

        public void OnBackInvoked()
        {
            _onBackInvoked();
        }
    }
}
