using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Media.Imaging;
using CastSieve.Sorting;

namespace CastSieve.Desktop;

public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Changed(name);
    }

    protected void Changed(string? name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>一覧の見え方のうち、全部の行で同じもの(列の幅、サムネイルの大きさ)。</summary>
public sealed class ListLayout : Observable
{
    private double _file = 260, _source = 90, _characters = 250, _folders = 230, _status = 180;
    private bool _showThumbnails;
    private double _thumbnailSize = 80;

    public double File { get => _file; set => Set(ref _file, value); }
    public double Source { get => _source; set => Set(ref _source, value); }
    public double Characters { get => _characters; set => Set(ref _characters, value); }
    public double Folders { get => _folders; set => Set(ref _folders, value); }
    public double Status { get => _status; set => Set(ref _status, value); }

    public bool ShowThumbnails { get => _showThumbnails; set => Set(ref _showThumbnails, value); }
    public double ThumbnailSize { get => _thumbnailSize; set => Set(ref _thumbnailSize, value); }

    public void Resize(int column, double delta)
    {
        const double min = 40;
        switch (column)
        {
            case 0: File = Math.Max(min, File + delta); break;
            case 1: Source = Math.Max(min, Source + delta); break;
            case 2: Characters = Math.Max(min, Characters + delta); break;
            case 3: Folders = Math.Max(min, Folders + delta); break;
            case 4: Status = Math.Max(min, Status + delta); break;
        }
    }
}

/// <summary>一覧に並ぶもの(フォルダの見出しか、画像)。</summary>
public abstract class ListRow : Observable;

/// <summary>仕分け先のフォルダごとの見出し。クリックで折りたたむ。</summary>
public sealed class GroupRow(string name, int count, bool collapsed) : ListRow
{
    public string Name { get; } = name;
    public string Title { get; } = (collapsed ? "▶  " : "▼  ") + $"{name} ({count})";
}

/// <summary>画像1枚の行。</summary>
public sealed class ImageRow : ListRow
{
    private Bitmap? _thumbnail;
    private bool _striped;

    public ImageRow(SortItem item, ListLayout layout)
    {
        Item = item;
        Layout = layout;
    }

    public SortItem Item { get; }
    public ListLayout Layout { get; }

    public string FileName => Path.GetFileName(Item.Path);
    public string Source => Item.Source;

    /// <summary>キャラクターが決まらなかった画像は、推定の候補を確信度つきで出す。</summary>
    public string Characters =>
        Item.Characters.Count > 0 || Item.CandidateCharacters.Count == 0
            ? string.Join(", ", Item.Characters)
            : "候補: " + string.Join(", ", Item.CandidateCharacters.Take(3).Select(c => $"{c.Tag} {c.Score:P0}"));

    public string Folders => string.Join(", ", Item.Folders) + (Item.IsManual ? "(手動)" : "");
    public string Status => Item.Status;

    public string GroupName => Item.Folders.Count > 0 ? Item.Folders[0] : "(仕分け先なし)";

    public bool IsSkipped => Item.Skipped;
    public bool IsWaiting => Status == "実行待ち";
    public bool IsDone => Status is "コピー済" or "移動済";
    public bool IsFailed => Status.StartsWith("失敗", StringComparison.Ordinal);

    public Bitmap? Thumbnail { get => _thumbnail; set => Set(ref _thumbnail, value); }
    public bool Striped { get => _striped; set => Set(ref _striped, value); }

    /// <summary>仕分け先や状態が変わったので、表示し直す。</summary>
    public void Refresh() => Changed(null);

    /// <summary>並べ替えに使う、列の文字。</summary>
    public string Text(int column) => column switch
    {
        0 => FileName,
        1 => Source,
        2 => Characters,
        3 => Folders,
        _ => Status,
    };
}
