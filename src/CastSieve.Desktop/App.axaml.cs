using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;

namespace CastSieve.Desktop;

public sealed class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();
            desktop.MainWindow = window;

            // Mac の画面上端の、アプリ名のメニュー (Windows では使われない)
            var about = new NativeMenuItem("CastSieve について");
            about.Click += (_, _) => window.ShowAbout();
            NativeMenu.SetMenu(this, new NativeMenu { about });
        }
        base.OnFrameworkInitializationCompleted();
    }

    public static void UseTheme(ThemeMode mode)
    {
        if (Current == null) return;
        Current.RequestedThemeVariant = mode switch
        {
            ThemeMode.Light => ThemeVariant.Light,
            ThemeMode.Dark => ThemeVariant.Dark,
            _ => ThemeVariant.Default, // OS の設定に合わせ、切り替えにも追従する
        };
    }
}
