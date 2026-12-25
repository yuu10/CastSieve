using Avalonia.Controls;
using Avalonia.Input;

namespace CastSieve.Desktop;

// メニュー (Mac では画面上端のメニューバーに出る)
public partial class MainWindow
{
    private void SetUpMenu()
    {
        var grouping = Check("フォルダ別にグループ表示", () => _settings.GroupByFolder, () =>
        {
            _settings.GroupByFolder = !_settings.GroupByFolder;
            if (!_busy) RebuildList();
        });
        var thumbnails = Check("サムネイルを表示", () => _settings.ShowThumbnails, () =>
        {
            _settings.ShowThumbnails = !_settings.ShowThumbnails;
            ApplyThumbnailSettings();
        });
        var sizes = Choices("サムネイルの大きさ", [("小(48px)", 48), ("中(80px)", 80), ("大(120px)", 120)],
            () => _settings.ThumbnailSize, size =>
            {
                _settings.ThumbnailSize = size;
                ApplyThumbnailSettings();
            });
        var themes = Choices("テーマ",
            [("システムに合わせる", ThemeMode.System), ("ライト", ThemeMode.Light), ("ダーク", ThemeMode.Dark)],
            () => _settings.Theme, mode =>
            {
                _settings.Theme = mode;
                App.UseTheme(mode);
            });

        var manual = new NativeMenuItem("使い方") { Gesture = new KeyGesture(Key.F1) };
        manual.Click += async (_, _) => await ShowManualAsync();
        var help = new NativeMenu { manual };
        if (!OperatingSystem.IsMacOS()) // Mac では、アプリ名のメニューにある
        {
            var about = new NativeMenuItem("CastSieve について");
            about.Click += (_, _) => ShowAbout();
            help.Add(new NativeMenuItemSeparator());
            help.Add(about);
        }

        NativeMenu.SetMenu(this, new NativeMenu
        {
            new NativeMenuItem("表示")
            {
                Menu = new NativeMenu
                {
                    grouping, new NativeMenuItemSeparator(), thumbnails, sizes, new NativeMenuItemSeparator(), themes,
                },
            },
            new NativeMenuItem("ヘルプ") { Menu = help },
        });
    }

    private NativeMenuItem Check(string label, Func<bool> current, Action toggle)
    {
        var item = new NativeMenuItem(label) { ToggleType = MenuItemToggleType.CheckBox, IsChecked = current() };
        item.Click += (_, _) =>
        {
            toggle();
            _settings.Save();
            item.IsChecked = current(); // 自動で切り替わるかどうかは OS で違うので、設定に合わせ直す
        };
        return item;
    }

    private NativeMenuItem Choices<T>(string label, (string Label, T Value)[] choices, Func<T> current, Action<T> choose)
    {
        var menu = new NativeMenu();
        var items = new List<(NativeMenuItem Item, T Value)>();
        void Sync()
        {
            foreach (var (item, value) in items)
                item.IsChecked = EqualityComparer<T>.Default.Equals(value, current());
        }

        foreach (var (text, value) in choices)
        {
            var item = new NativeMenuItem(text) { ToggleType = MenuItemToggleType.Radio };
            item.Click += (_, _) =>
            {
                choose(value);
                _settings.Save();
                Sync();
            };
            items.Add((item, value));
            menu.Add(item);
        }
        Sync();
        return new NativeMenuItem(label) { Menu = menu };
    }
}
