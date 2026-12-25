using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using CastSieve.Sorting;
using CastSieve.Tagging;

namespace CastSieve.Desktop;

/// <summary>メイン画面。一覧の表示は MainWindow.List.cs、メニューは MainWindow.Menu.cs。</summary>
public partial class MainWindow : Window
{
    private readonly AppSettings _settings = AppSettings.Load();
    private CancellationTokenSource? _cts;

    // 「解析して確認」の結果。「この結果で実行」はこの内容のままコピー/移動する。設定を変えると無効になる
    private SortPlan? _plan;
    private bool _busy;

    public MainWindow()
    {
        InitializeComponent();
        App.UseTheme(_settings.Theme);

        foreach (var model in ModelCatalog.All) ModelBox.Items.Add(model.DisplayName);
        ModelBox.SelectedIndex = 0;
        UseGpu.IsVisible = WdTagger.SupportsGpu;

        AnalyzeButton.Click += async (_, _) => await AnalyzeAsync();
        RunButton.Click += async (_, _) => await ExecutePlanAsync();
        CancelButton.Click += (_, _) => _cts?.Cancel();
        InputBrowse.Click += async (_, _) => { if (await PickFolderAsync() is { } path) SetInputFolder(path); };
        OutputBrowse.Click += async (_, _) => { if (await PickFolderAsync() is { } path) OutputBox.Text = path; };
        OverridesBrowse.Click += async (_, _) => { if (await PickFileAsync() is { } path) OverridesBox.Text = path; };

        // 入力欄を手で書き換えたときも、出力フォルダを合わせる(プログラムからの設定では反応しない)
        InputBox.TextChanged += (_, _) => { if (InputBox.IsKeyboardFocusWithin) SetDefaultOutput(InputBox.Text); };

        WatchOptions();
        SetUpList();
        SetUpMenu();

        AddDrop(this, SetInputFolder);
        AddDrop(OutputBox, path => OutputBox.Text = Directory.Exists(path) ? path : Path.GetDirectoryName(path) ?? path);
        AddDrop(OverridesBox, path => { if (File.Exists(path)) OverridesBox.Text = path; });

        UpdateButtons();
        Closed += (_, _) => _cts?.Cancel();
    }

    // ---- 入力 --------------------------------------------------------------

    private async Task<string?> PickFolderAsync()
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions());
        return folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
    }

    private async Task<string?> PickFileAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            FileTypeFilter =
            [
                new FilePickerFileType("テキスト/CSV")
                {
                    Patterns = ["*.txt", "*.csv"],
                    AppleUniformTypeIdentifiers = ["public.plain-text", "public.comma-separated-values-text"],
                },
                FilePickerFileTypes.All,
            ],
        });
        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    /// <summary>フォルダやファイルのドラッグ&amp;ドロップを受ける(処理中は受け付けない)。</summary>
    private void AddDrop(Control target, Action<string> apply)
    {
        target.AddHandler(DragDrop.DragOverEvent, (_, e) =>
        {
            e.DragEffects = !_busy && e.DataTransfer.Contains(DataFormat.File) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }, RoutingStrategies.Bubble);
        target.AddHandler(DragDrop.DropEvent, (_, e) =>
        {
            e.Handled = true;
            string? path = e.DataTransfer.TryGetFiles()?.FirstOrDefault()?.TryGetLocalPath();
            if (!_busy && !string.IsNullOrEmpty(path)) apply(path);
        }, RoutingStrategies.Bubble);
    }

    /// <summary>入力フォルダを設定する。ファイルが落とされたときは、そのファイルのあるフォルダにする。</summary>
    private void SetInputFolder(string path)
    {
        string? folder = Directory.Exists(path) ? path : Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
        folder = Path.TrimEndingDirectorySeparator(folder);

        InputBox.Text = folder;
        SetDefaultOutput(folder);
    }

    /// <summary>出力フォルダを、入力フォルダの中の sorted にする(前に入っていた値は置き換える)。</summary>
    private void SetDefaultOutput(string? inputFolder)
    {
        if (!string.IsNullOrWhiteSpace(inputFolder))
            OutputBox.Text = Path.Combine(inputFolder, "sorted");
    }

    /// <summary>「操作(コピー/移動)」以外の設定を変えたら、解析の結果を無効にする。</summary>
    private void WatchOptions()
    {
        foreach (var box in new[] { InputBox, OutputBox, OverridesBox })
            box.TextChanged += (_, _) => OnOptionChanged();
        foreach (var check in new[] { Recursive, UseDanbooru, Aliases, Infer, InferUnknown, UseGpu, Underscore, IncludeUnknown, IncludeNoMetadata })
            check.IsCheckedChanged += (_, _) => OnOptionChanged();
        foreach (var combo in new[] { MultiBox, ModelBox })
            combo.SelectionChanged += (_, _) => OnOptionChanged();
        foreach (var number in new[] { MinPosts, Threshold })
            number.ValueChanged += (_, _) => OnOptionChanged();
    }

    private void OnOptionChanged()
    {
        if (_plan == null) return;

        _plan = null;
        Summary.IsVisible = false;
        SetStale(true);
        StatusText.Text = "設定が変わったため、解析結果を無効にしました。もう一度「解析して確認」を押してください";
        UpdateButtons();
    }

    private SortOptions CreateSortOptions() => new()
    {
        InputDir = InputBox.Text ?? "",
        OutputDir = OutputBox.Text ?? "",
        Recursive = Recursive.IsChecked == true,
        Multi = MultiBox.SelectedIndex switch
        {
            1 => MultiMode.FirstOnly,
            2 => MultiMode.EachFolder,
            _ => MultiMode.MultipleFolder,
        },
        UseDanbooru = UseDanbooru.IsChecked == true,
        ResolveAliases = Aliases.IsChecked == true,
        UnderscoreFolderNames = Underscore.IsChecked == true,
        MinPostCount = (int)(MinPosts.Value ?? 0),
        OverridesPath = string.IsNullOrWhiteSpace(OverridesBox.Text) ? null : OverridesBox.Text,
        InferFromImage = Infer.IsChecked == true,
        InferUnknown = InferUnknown.IsChecked == true,
        TaggerModelId = ModelCatalog.All[Math.Max(0, ModelBox.SelectedIndex)].Id,
        CharacterThreshold = (double)(Threshold.Value ?? 0.85m),
        UseGpu = UseGpu.IsChecked == true,
        IncludeUnknown = IncludeUnknown.IsChecked == true,
        IncludeNoMetadata = IncludeNoMetadata.IsChecked == true,
    };

    // ---- 解析と実行 --------------------------------------------------------

    private Progress<SortProgress> CreateProgress() => new(p =>
    {
        StatusText.Text = $"{p.Phase}: {p.Done}/{p.Total}";
        Bar.Maximum = Math.Max(1, p.Total);
        Bar.Value = p.Done;
    });

    /// <summary>「解析して確認」: 仕分け先を決めて一覧に出す。ファイルは変更せず、結果をメモリに保持する。</summary>
    private async Task AnalyzeAsync()
    {
        if (!Directory.Exists(InputBox.Text))
        {
            await Dialogs.ShowAsync(this, "入力フォルダを選択してください。");
            return;
        }
        if (string.IsNullOrWhiteSpace(OutputBox.Text))
        {
            await Dialogs.ShowAsync(this, "出力フォルダを選択してください。");
            return;
        }

        var options = CreateSortOptions();
        _plan = null;
        ClearList();
        SetStale(false);
        SetBusy(true);
        _cts = new CancellationTokenSource();

        try
        {
            if (options.InferFromImage && !await EnsureModelAsync(ModelCatalog.Find(options.TaggerModelId), _cts.Token))
            {
                StatusText.Text = "推定モデルを用意できなかったため、解析を開始しませんでした";
                return;
            }

            var plan = await SortService.PlanAsync(options, CreateProgress(), new Progress<SortItem>(AddRow), _cts.Token);
            _plan = plan;
            StatusText.Text = DescribePlan(plan);
            ShowSummary(plan);
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "中止しました(途中までの解析結果は使えません。もう一度「解析して確認」を押してください)";
            SetStale(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            StatusText.Text = "エラーで停止しました";
            await Dialogs.ShowAsync(this, ex.Message);
        }
        finally
        {
            EndWork();
        }
    }

    private static string DescribePlan(SortPlan plan)
    {
        if (plan.Items.Count == 0) return "対象の画像が見つかりませんでした";

        int skipped = plan.Items.Count - plan.TargetCount;
        string text = $"{plan.Items.Count} 件を解析しました(実行の対象 {plan.TargetCount} 件"
                      + (skipped > 0 ? $"、対象外 {skipped} 件" : "")
                      + ")。";
        text += plan.TargetCount > 0
            ? "内容を確認して「この結果で実行」を押してください"
            : "実行の対象がないため、実行できません";
        if (plan.Notes.Count > 0) text += " / " + string.Join(" / ", plan.Notes);
        if (plan.Warning != null) text += " / 注意: " + plan.Warning;
        return text;
    }

    /// <summary>「この結果で実行」: 解析の結果のとおりにコピー/移動する。再解析はしない。</summary>
    private async Task ExecutePlanAsync()
    {
        var plan = _plan;
        if (_busy || plan == null || plan.Executed || plan.TargetCount == 0) return;

        var action = ActionBox.SelectedIndex == 1 ? SortAction.Move : SortAction.Copy;
        if (action == SortAction.Move &&
            !await Dialogs.ConfirmAsync(this, $"{plan.TargetCount} 件の画像を、元の場所から出力フォルダへ移動します。よろしいですか?"))
        {
            return;
        }

        SetBusy(true);
        _cts = new CancellationTokenSource();
        string verb = action == SortAction.Move ? "移動" : "コピー";

        try
        {
            var report = await SortService.ExecuteAsync(
                plan, action, CreateProgress(), new Progress<SortItem>(UpdateRow), _cts.Token);

            int failed = report.Items.Count(i => i.Status.StartsWith("失敗", StringComparison.Ordinal));
            StatusText.Text = $"{report.Items.Count - failed} 件を{verb}しました"
                              + (failed > 0 ? $"(失敗 {failed} 件。「状態」列を確認してください)" : "")
                              + " / 記録は出力フォルダの sort_log_日時.csv にあります"
                              + "。続けて仕分けるには、もう一度「解析して確認」を押してください";
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "中止しました(一部はすでに処理済みです。「状態」列と sort_log_日時.csv を確認してください)";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            StatusText.Text = "エラーで停止しました";
            await Dialogs.ShowAsync(this, ex.Message);
        }
        finally
        {
            if (plan.Executed)
            {
                ShowSummary(plan); // 完了・失敗の件数を足して表示する
                if (ReferenceEquals(_plan, plan)) _plan = null; // 実行した結果は、もう一度実行できない
            }
            EndWork();
        }
    }

    private void EndWork()
    {
        _cts?.Dispose();
        _cts = null;
        SetBusy(false);
    }

    /// <summary>実行できるのは、処理中でなく、実行済みでない解析結果に対象の画像があるときだけ。</summary>
    private void UpdateButtons()
    {
        AnalyzeButton.IsEnabled = !_busy;
        CancelButton.IsEnabled = _busy;
        RunButton.IsEnabled = !_busy && _plan is { Executed: false, TargetCount: > 0 };
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        PathPanel.IsEnabled = !busy;
        OptionsPanel.IsEnabled = !busy;
        UpdateButtons();
        if (!busy) RebuildList(); // 処理中は届いた順に足していき、終わってからグループ分けと並べ替えをする
    }

    /// <summary>推定モデルが未取得なら、確認してからダウンロードする。使える状態になれば true。</summary>
    private async Task<bool> EnsureModelAsync(TaggerModel model, CancellationToken ct)
    {
        if (ModelCatalog.IsInstalled(model)) return true;

        string dir = ModelCatalog.DirectoryFor(model);
        if (!await Dialogs.ConfirmAsync(
                this,
                $"画像から推定するためのモデル「{model.DisplayName}」がまだありません。\n"
                + "Hugging Face からダウンロードします(数百MB以上あります)。\n\n"
                + $"保存先: {dir}\n\nダウンロードしますか?"))
        {
            return false;
        }

        var progress = new Progress<DownloadProgress>(p =>
        {
            long doneMb = p.BytesDone / (1024 * 1024);
            if (p.BytesTotal is long total && total > 0)
            {
                StatusText.Text = $"モデルをダウンロード中: {p.FileName} ({doneMb} / {total / (1024 * 1024)} MB)";
                Bar.Maximum = total;
                Bar.Value = p.BytesDone;
            }
            else
            {
                StatusText.Text = $"モデルをダウンロード中: {p.FileName} ({doneMb} MB)";
            }
        });

        try
        {
            await ModelDownloader.DownloadAsync(model, null, progress, ct);
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException)
        {
            await Dialogs.ShowAsync(
                this,
                $"ダウンロードに失敗しました。\n{ex.Message}\n\n"
                + "手動で用意する場合は、次のフォルダに model.onnx と selected_tags.csv を置いてください。\n" + dir);
            return false;
        }
    }

    // ---- 集計 --------------------------------------------------------------

    /// <summary>解析(や実行)の結果を、件数のラベルで一覧の上に出す。</summary>
    private void ShowSummary(SortPlan plan)
    {
        Summary.Children.Clear();
        Summary.IsVisible = plan.Items.Count > 0;

        string[] special = [FolderNames.Unknown, FolderNames.NoMetadata, FolderNames.Multiple];
        int In(string folder) => plan.Items.Count(i => i.Folders.Contains(folder));
        int characters = plan.Items.SelectMany(i => i.Folders)
            .Where(f => !special.Contains(f)).Distinct(StringComparer.OrdinalIgnoreCase).Count();

        void Add(string label, int count, string color, string unit = "件", bool always = false)
        {
            if (count == 0 && !always) return;
            Summary.Children.Add(new Border
            {
                Classes = { "chip", color },
                Child = new TextBlock { Text = $"{label} {count} {unit}" },
            });
        }

        Add("解析", plan.Items.Count, "gray", always: true);
        Add("実行の対象", plan.TargetCount, "blue", always: true);
        Add("対象外", plan.Items.Count - plan.TargetCount, "gray");
        Add("キャラクター", characters, "teal", "種", always: true);
        Add("複数キャラ", In(FolderNames.Multiple), "teal");
        Add("不明", In(FolderNames.Unknown), "amber");
        Add("メタデータなし", In(FolderNames.NoMetadata), "amber");
        Add("完了", plan.Items.Count(i => i.Status is "コピー済" or "移動済"), "green");
        Add("失敗", plan.Items.Count(i => i.Status.StartsWith("失敗", StringComparison.Ordinal)), "red");
    }

    // ---- ファイルを開く ----------------------------------------------------

    /// <summary>画像を、その種類に関連付けられたアプリで開く。移動した画像は移動先を開く。</summary>
    private async Task OpenImageAsync(SortItem item)
    {
        string path = CurrentFilePath(item);
        if (!File.Exists(path))
        {
            await Dialogs.ShowAsync(this, $"ファイルが見つかりません。\n{path}");
            return;
        }
        await OpenWithDefaultAppAsync(path);
    }

    private async Task OpenWithDefaultAppAsync(string path)
    {
        try
        {
            // Mac で UseShellExecute を使うと、実行権限の付いたファイルを実行してしまうことがあるので、open に渡す
            var start = OperatingSystem.IsMacOS()
                ? new ProcessStartInfo("/usr/bin/open") { ArgumentList = { path } }
                : new ProcessStartInfo(path) { UseShellExecute = true };
            Process.Start(start)?.Dispose();
        }
        catch (Win32Exception ex)
        {
            // 関連付けられたアプリがないときなど
            await Dialogs.ShowAsync(this, $"ファイルを開けませんでした。\n{ex.Message}");
        }
    }

    /// <summary>埋め込みのマニュアルを書き出して、ブラウザーで開く。</summary>
    private async Task ShowManualAsync()
    {
        string path = Path.Combine(AppPaths.DataRoot, "manual.html");
        try
        {
            Directory.CreateDirectory(AppPaths.DataRoot);
            await using var source = Assembly.GetExecutingAssembly().GetManifestResourceStream("manual.html")!;
            await using (var file = File.Create(path))
                await source.CopyToAsync(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await Dialogs.ShowAsync(this, $"マニュアルを開けませんでした。\n{ex.Message}");
            return;
        }
        await OpenWithDefaultAppAsync(path);
    }

    internal async void ShowAbout()
    {
        string version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "";
        await Dialogs.ShowAsync(
            this, $"CastSieve\nバージョン {version}\n\nDanbooru のタグ情報でキャラクターを判別して、画像を仕分けます。", "CastSieve について");
    }
}
