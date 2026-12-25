using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace CastSieve.Desktop;

/// <summary>メッセージの表示・確認と、仕分け先の入力。</summary>
internal static class Dialogs
{
    public static Task ShowAsync(Window owner, string message, string title = "CastSieve") =>
        Create(title, Message(message), "OK", null, () => true).ShowDialog<bool?>(owner);

    public static async Task<bool> ConfirmAsync(Window owner, string message) =>
        await Create("CastSieve", Message(message), "はい", "いいえ", () => true).ShowDialog<bool?>(owner) == true;

    /// <summary>仕分け先のフォルダ名を、一覧から選ぶか入力してもらう。やめたときは null。</summary>
    public static async Task<string?> AskFolderAsync(Window owner, int count, List<string> choices, string initial)
    {
        var box = new ComboBox
        {
            IsEditable = true,
            ItemsSource = choices,
            Text = initial,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        var body = new StackPanel
        {
            Spacing = 10,
            Width = 420,
            Children = { Message($"選んだ {count} 件の仕分け先にするフォルダ名を、一覧から選ぶか入力してください。"), box },
        };
        var dialog = Create("仕分け先を指定", body, "OK", "キャンセル", () => !string.IsNullOrWhiteSpace(box.Text));
        dialog.Opened += (_, _) => box.Focus();
        return await dialog.ShowDialog<bool?>(owner) == true ? box.Text?.Trim() : null;
    }

    private static TextBlock Message(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap, MaxWidth = 460 };

    private static Window Create(string title, Control body, string ok, string? cancel, Func<bool> canAccept)
    {
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 10,
        };
        var dialog = new Window
        {
            Title = title,
            SizeToContent = SizeToContent.WidthAndHeight,
            CanResize = false,
            ShowInTaskbar = false,
            MinWidth = 300,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel { Margin = new Avalonia.Thickness(18, 16), Spacing = 18, Children = { body, buttons } },
        };

        var accept = new Button { Content = ok, IsDefault = true, IsCancel = cancel == null, Classes = { "role", "primary" } };
        accept.Click += (_, _) =>
        {
            if (canAccept()) dialog.Close(true);
        };
        buttons.Children.Add(accept);
        if (cancel != null)
        {
            var no = new Button { Content = cancel, IsCancel = true, Classes = { "role" } };
            no.Click += (_, _) => dialog.Close(false);
            buttons.Children.Add(no);
        }
        return dialog;
    }
}
