using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CastSieve.Imaging;
using CastSieve.Sorting;

namespace CastSieve.Desktop;

// 結果の一覧: 行・グループ・並べ替え・サムネイル・仕分け先の手動指定
public partial class MainWindow
{
    private static readonly string[] ColumnTitles = ["ファイル", "メタデータ", "検出キャラクター", "仕分け先", "状態"];

    private readonly ListLayout _layout = new();
    private readonly Button[] _headers = new Button[ColumnTitles.Length];

    private readonly List<ImageRow> _rows = []; // 解析した順
    private readonly Dictionary<SortItem, ImageRow> _rowOf = [];
    private readonly HashSet<string> _collapsed = new(StringComparer.OrdinalIgnoreCase);
    private ObservableCollection<ListRow> _shown = [];

    // 見出しをクリックして選んだ並べ替え (-1 = 解析した順 = ファイル名の昇順)
    private int _sortColumn = -1;
    private bool _sortDescending;

    // サムネイルはメモリ上だけ。追い出すときは行からも外す(描画中かもしれないので Dispose はせず、GC に任せる)
    private readonly LruCache<ImageRow, (ImageRow Row, Bitmap? Bitmap)> _thumbnails =
        new(300, entry => entry.Row.Thumbnail = null);
    private readonly HashSet<ImageRow> _pendingThumbnails = [];
    private readonly SemaphoreSlim _thumbnailGate = new(2); // 同時に作るのは2枚まで
    private int _thumbnailGeneration; // 設定変更や新しい解析のたびに増やし、古い読み込み結果を捨てる

    private void SetUpList()
    {
        for (int i = 0; i < ColumnTitles.Length; i++)
        {
            int column = i;
            var button = new Button { Content = ColumnTitles[i], Classes = { "header" } };
            button.Click += (_, _) => SortBy(column);
            _headers[i] = button;

            var resize = new Thumb { Classes = { "resize" } };
            resize.DragDelta += (_, e) => _layout.Resize(column, e.Vector.X);

            var cell = new Panel { Children = { button, resize } };
            string width = column switch
            {
                0 => nameof(ListLayout.File),
                1 => nameof(ListLayout.Source),
                2 => nameof(ListLayout.Characters),
                3 => nameof(ListLayout.Folders),
                _ => nameof(ListLayout.Status),
            };
            void Apply() => cell.Width = column switch
            {
                0 => _layout.File,
                1 => _layout.Source,
                2 => _layout.Characters,
                3 => _layout.Folders,
                _ => _layout.Status,
            };
            _layout.PropertyChanged += (_, e) => { if (e.PropertyName == width) Apply(); };
            Apply();
            Header.Children.Add(cell);
        }

        List.ItemsSource = _shown;
        List.ContextMenu = BuildListMenu();
        List.DoubleTapped += async (_, e) =>
        {
            if ((e.Source as StyledElement)?.DataContext is ImageRow row) await OpenImageAsync(row.Item);
        };
        List.AddHandler(KeyDownEvent, OnListKeyDown, RoutingStrategies.Tunnel);
        List.AddHandler(ScrollViewer.ScrollChangedEvent, (_, e) =>
        {
            // 横にスクロールしたとき、見出しも一緒に動かす
            if (e.Source is ScrollViewer scroll) Header.RenderTransform = new TranslateTransform(-scroll.Offset.X, 0);
        });
        List.ContainerPrepared += (_, e) =>
        {
            if (e.Index < _shown.Count && _shown[e.Index] is ImageRow row) RequestThumbnail(row);
        };
        ApplyThumbnailSettings();
    }

    private async void OnListKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.F2)
        {
            e.Handled = true;
            await AssignSelectedAsync();
        }
        else if (e.Key == Key.Enter)
        {
            e.Handled = true;
            if (List.SelectedItem is GroupRow group) ToggleGroup(group);
            else if (FocusedImage() is { } row) await OpenImageAsync(row.Item);
        }
    }

    // ---- 行 ----------------------------------------------------------------

    private void ClearList()
    {
        _rows.Clear();
        _rowOf.Clear();
        _collapsed.Clear();
        ResetThumbnails();
        Show([]);
        Summary.IsVisible = false;
    }

    private void Show(ObservableCollection<ListRow> rows)
    {
        _shown = rows;
        List.ItemsSource = rows;
    }

    private void AddRow(SortItem item)
    {
        var row = new ImageRow(item, _layout) { Striped = _rows.Count % 2 == 1 };
        _rows.Add(row);
        _rowOf[item] = row;
        if (_busy) _shown.Add(row);
        else RebuildList(); // 処理が終わった後に届いた、最後の行
    }

    /// <summary>実行中に、処理した画像の「状態」を更新する。</summary>
    private void UpdateRow(SortItem item)
    {
        if (_rowOf.TryGetValue(item, out var row)) row.Refresh();
    }

    /// <summary>設定を変えたか中止して、解析結果が無効になっている(灰色で出す)。</summary>
    private void SetStale(bool stale) => List.Classes.Set("stale", stale);

    /// <summary>並べ替えとグループ分けをして、一覧を作り直す。選択とスクロールの位置は保つ。</summary>
    private void RebuildList()
    {
        IEnumerable<ImageRow> sorted = _rows;
        if (_sortColumn >= 0)
        {
            var comparer = Comparer<ImageRow>.Create((a, b) =>
            {
                int result = NaturalComparer.Instance.Compare(a.Text(_sortColumn), b.Text(_sortColumn));
                if (result == 0) result = NaturalComparer.Instance.Compare(a.FileName, b.FileName);
                return _sortDescending ? -result : result;
            });
            sorted = _rows.Order(comparer);
        }

        var shown = new List<ListRow>();
        if (_settings.GroupByFolder)
        {
            // 名前順。_ で始まる特別なフォルダは最後
            var groups = sorted
                .GroupBy(r => r.GroupName, StringComparer.OrdinalIgnoreCase)
                .OrderBy(g => g.Key.StartsWith('_') ? 1 : 0)
                .ThenBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase);
            foreach (var group in groups)
            {
                bool collapsed = _collapsed.Contains(group.Key);
                shown.Add(new GroupRow(group.Key, group.Count(), collapsed));
                if (!collapsed) shown.AddRange(group);
            }
        }
        else
        {
            shown.AddRange(sorted);
        }

        bool striped = false;
        foreach (var row in shown)
        {
            if (row is ImageRow image)
            {
                image.Striped = striped;
                striped = !striped;
            }
            else
            {
                striped = false;
            }
        }

        var selected = SelectedImages().ToHashSet();
        var scroll = List.Scroll;
        var offset = scroll?.Offset ?? default;
        Show(new ObservableCollection<ListRow>(shown));
        if (selected.Count > 0)
        {
            List.Selection.BeginBatchUpdate();
            for (int i = 0; i < shown.Count; i++)
                if (shown[i] is ImageRow row && selected.Contains(row)) List.Selection.Select(i);
            List.Selection.EndBatchUpdate();
        }
        if (scroll != null) Dispatcher.UIThread.Post(() => scroll.Offset = offset, DispatcherPriority.Background);
    }

    /// <summary>見出しをクリックすると、その列で昇順に並べる。同じ列をもう一度クリックすると降順にする。</summary>
    private void SortBy(int column)
    {
        _sortDescending = column == _sortColumn && !_sortDescending;
        _sortColumn = column;
        for (int i = 0; i < _headers.Length; i++)
            _headers[i].Content = ColumnTitles[i] + (i == column ? (_sortDescending ? " ▼" : " ▲") : "");
        if (!_busy) RebuildList();
    }

    private void OnGroupPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.Properties.IsLeftButtonPressed || (sender as StyledElement)?.DataContext is not GroupRow group) return;
        e.Handled = true; // 見出しは選択しない
        ToggleGroup(group);
    }

    private void ToggleGroup(GroupRow group)
    {
        if (_busy) return;
        if (!_collapsed.Remove(group.Name)) _collapsed.Add(group.Name);
        RebuildList();
    }

    // ---- サムネイル --------------------------------------------------------

    /// <summary>表示設定を一覧に反映する。作り済みのサムネイルは捨てて、見えている行から作り直す。</summary>
    private void ApplyThumbnailSettings()
    {
        ResetThumbnails();
        _layout.ShowThumbnails = _settings.ShowThumbnails;
        _layout.ThumbnailSize = _settings.ThumbnailSize;
        foreach (var container in List.GetRealizedContainers())
            if (container.DataContext is ImageRow row) RequestThumbnail(row);
    }

    private void ResetThumbnails()
    {
        _thumbnailGeneration++;
        _pendingThumbnails.Clear();
        _thumbnails.Clear();
    }

    private async void RequestThumbnail(ImageRow row)
    {
        if (!_settings.ShowThumbnails) return;
        if (_thumbnails.TryGet(row, out _)) return; // 行が持っている
        if (!_pendingThumbnails.Add(row)) return;

        int generation = _thumbnailGeneration;
        // 画面の拡大率に合わせた画素数で作る (Mac の Retina など)
        int size = (int)Math.Ceiling(_settings.ThumbnailSize * RenderScaling);
        await Task.Yield(); // 行が一覧に組み込まれてから、見えているかを調べる
        await _thumbnailGate.WaitAsync();
        try
        {
            // 待っている間にスクロールや設定変更があったら、読み込まずにやめる
            if (generation != _thumbnailGeneration || List.ContainerFromItem(row) == null) return;

            string path = CurrentFilePath(row.Item);
            var bitmap = await Task.Run(() => LoadThumbnail(path, size));
            if (generation != _thumbnailGeneration) return;

            _thumbnails.Set(row, (row, bitmap)); // 読めなかった画像は null を覚えて、読み直さない(灰色の枠のまま)
            row.Thumbnail = bitmap;
        }
        finally
        {
            _thumbnailGate.Release();
            if (generation == _thumbnailGeneration) _pendingThumbnails.Remove(row);
        }
    }

    private static Bitmap? LoadThumbnail(string path, int size)
    {
        byte[]? data = ThumbnailMaker.TryCreateBmp(path, size);
        return data == null ? null : new Bitmap(new MemoryStream(data));
    }

    /// <summary>移動した画像は、元の場所にはもうないので、移動先から読む。</summary>
    private static string CurrentFilePath(SortItem item) =>
        !File.Exists(item.Path) && item.Destinations.Count > 0 ? item.Destinations[^1] : item.Path;

    // ---- 仕分け先の手動指定 ------------------------------------------------

    /// <summary>仕分け先を手で変えられるのは、処理中でなく、実行前の解析結果があるときだけ。</summary>
    private bool CanEditPlan => !_busy && _plan is { Executed: false };

    private List<ImageRow> SelectedImages() => List.SelectedItems?.OfType<ImageRow>().ToList() ?? [];

    private List<SortItem> SelectedSortItems() => SelectedImages().Select(r => r.Item).ToList();

    /// <summary>複数選んでいても、開くのは1枚だけ (大量に開かないように)。</summary>
    private ImageRow? FocusedImage() =>
        (FocusManager?.GetFocusedElement() as ListBoxItem)?.DataContext as ImageRow ?? SelectedImages().FirstOrDefault();

    private ContextMenu BuildListMenu()
    {
        var open = new MenuItem { Header = "ファイルを開く", InputGesture = new KeyGesture(Key.Enter) };
        open.Click += async (_, _) => { if (FocusedImage() is { } row) await OpenImageAsync(row.Item); };
        var assign = new MenuItem { Header = "仕分け先を指定...", InputGesture = new KeyGesture(Key.F2) };
        assign.Click += async (_, _) => await AssignSelectedAsync();
        var reset = new MenuItem { Header = "自動の仕分け先に戻す" };
        reset.Click += (_, _) =>
        {
            var plan = _plan;
            var selected = SelectedSortItems();
            if (plan == null || !CanEditPlan || selected.Count == 0) return;
            plan.ResetToAutomatic(selected);
            RefreshRows(plan, selected);
            StatusText.Text = $"{selected.Count} 件を、解析で決まった仕分け先に戻しました";
        };

        var menu = new ContextMenu();
        menu.Opening += (_, _) =>
        {
            // 候補のキャラクターは、選んでいる画像に合わせて毎回作り直す
            var selected = SelectedSortItems();
            bool editable = CanEditPlan && selected.Count > 0;
            open.IsEnabled = selected.Count > 0; // 開くのは、解析結果が無効になっていても、実行の後でもできる
            assign.IsEnabled = editable;
            reset.IsEnabled = editable && selected.Any(i => i.IsManual);

            menu.Items.Clear();
            menu.Items.Add(open);
            menu.Items.Add(new Separator());
            if (editable)
            {
                var candidates = selected
                    .SelectMany(i => i.CandidateFolders)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Take(8)
                    .ToList();
                foreach (string folder in candidates)
                {
                    // 文字の _ がアクセスキーの指定にならないよう、TextBlock で出す
                    var item = new MenuItem { Header = new TextBlock { Text = $"候補: {folder}" } };
                    item.Click += (_, _) => Assign(selected, folder);
                    menu.Items.Add(item);
                }
                if (candidates.Count > 0) menu.Items.Add(new Separator());
            }
            menu.Items.Add(assign);
            menu.Items.Add(reset);
        };
        menu.Items.Add(open); // 空のメニューは開かないので、1つ入れておく
        return menu;
    }

    /// <summary>選んでいる画像の仕分け先を、ダイアログで選ぶか入力して決める。</summary>
    private async Task AssignSelectedAsync()
    {
        var plan = _plan;
        var selected = SelectedSortItems();
        if (plan == null || !CanEditPlan || selected.Count == 0) return;

        // 選んでいる画像の候補を先に、そのあとにこの結果に出てくるキャラクターを並べる
        var choices = selected
            .SelectMany(i => i.CandidateFolders)
            .Concat(plan.CharacterFolders())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        string initial = selected.Count == 1
            ? selected[0].Folders.FirstOrDefault(f => !f.StartsWith('_')) ?? selected[0].CandidateFolders.FirstOrDefault() ?? ""
            : "";

        string? folder = await Dialogs.AskFolderAsync(this, selected.Count, choices, initial);
        if (!string.IsNullOrWhiteSpace(folder)) Assign(selected, folder);
    }

    private void Assign(List<SortItem> items, string folder)
    {
        var plan = _plan;
        if (plan == null || !CanEditPlan) return;

        string name = plan.AssignManually(items, folder);
        RefreshRows(plan, items);
        StatusText.Text = $"{items.Count} 件の仕分け先を「{name}」にしました(「この結果で実行」で反映されます)";
    }

    /// <summary>仕分け先を変えた行の表示・グループ・集計・ボタンを更新する。</summary>
    private void RefreshRows(SortPlan plan, List<SortItem> items)
    {
        foreach (var item in items) UpdateRow(item);
        RebuildList();
        ShowSummary(plan);
        UpdateButtons();
    }
}
