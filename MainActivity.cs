using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Microsoft.Xna.Framework;

namespace LastMechanic;

[Activity(
    Label = "LAST MECHANIC",
    MainLauncher = true,
    Icon = "@drawable/icon",
    Theme = "@android:style/Theme.Material.NoActionBar",
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden,
    ScreenOrientation = ScreenOrientation.Landscape,
    Exported = true)]
public sealed class MainActivity : Microsoft.Xna.Framework.AndroidGameActivity
{
    private Game1? game;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        game = new Game1();
        View gameView = (View)game.Services.GetService(typeof(View))!;
        SetContentView(gameView);
        game.Run();
    }
}
