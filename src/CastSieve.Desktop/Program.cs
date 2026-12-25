using Avalonia;

namespace CastSieve.Desktop;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        AppPaths.MigrateFromOldName(); // 設定などを読む前に、旧名 (MSorter) のフォルダを引き継ぐ
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
}
