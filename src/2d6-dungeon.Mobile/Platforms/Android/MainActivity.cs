using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using AndroidX.Core.View;
using c5m._2d6Dungeon.Mobile.Files;
using View = Android.Views.View;

namespace c5m._2d6Dungeon.Mobile;

// Landscape only, either way up.
[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, ScreenOrientation = ScreenOrientation.SensorLandscape,
    WindowSoftInputMode = SoftInput.AdjustResize,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        // SafeAreaEdges="All" on the page should shrink the web view above the keyboard. It did with
        // MAUI 10.0.20 and does not with 10.0.60 to 10.0.130 (observed on Android 15): the keyboard
        // covers the bottom of the page. So the activity's content is padded here.
        var content = FindViewById(Android.Resource.Id.Content)!;
        ViewCompat.SetOnApplyWindowInsetsListener(content, new AboveKeyboard());
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        DeviceFileExchange.OnActivityResult(requestCode, resultCode, data);
    }

    private sealed class AboveKeyboard : Java.Lang.Object, IOnApplyWindowInsetsListener
    {
        public WindowInsetsCompat? OnApplyWindowInsets(View? view, WindowInsetsCompat? insets)
        {
            if (view is not null && insets is not null)
            {
                var keyboard = insets.GetInsets(WindowInsetsCompat.Type.Ime())?.Bottom ?? 0;
                var systemBar = insets.GetInsets(WindowInsetsCompat.Type.SystemBars())?.Bottom ?? 0;

                // The page already keeps clear of the system bar, which the keyboard covers
                view.SetPadding(0, 0, 0, Math.Max(0, keyboard - systemBar));
            }

            return insets;
        }
    }
}
