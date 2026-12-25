using System.Globalization;

namespace CastSieve;

/// <summary>
/// エクスプローラーや Finder のように、数字を数の大きさで比べる (img2 → img10 の順)。
/// 数字以外は、いまの言語の順で、大文字と小文字を区別せずに比べる。
/// </summary>
public sealed class NaturalComparer : IComparer<string>
{
    public static readonly NaturalComparer Instance = new();

    public int Compare(string? x, string? y)
    {
        x ??= "";
        y ??= "";
        int i = 0, j = 0;
        while (i < x.Length && j < y.Length)
        {
            int a = ChunkEnd(x, i), b = ChunkEnd(y, j);
            var left = x.AsSpan(i, a - i);
            var right = y.AsSpan(j, b - j);
            int result = char.IsAsciiDigit(left[0]) && char.IsAsciiDigit(right[0])
                ? CompareNumbers(left, right)
                : CultureInfo.CurrentCulture.CompareInfo.Compare(left, right, CompareOptions.IgnoreCase);
            if (result != 0) return result;
            i = a;
            j = b;
        }
        return (x.Length - i).CompareTo(y.Length - j);
    }

    /// <summary>数字だけ、または数字以外だけが続く範囲の終わり。</summary>
    private static int ChunkEnd(string text, int start)
    {
        bool digit = char.IsAsciiDigit(text[start]);
        int end = start + 1;
        while (end < text.Length && char.IsAsciiDigit(text[end]) == digit) end++;
        return end;
    }

    /// <summary>桁数が多くてもあふれないよう、数値にせずに比べる (先頭の 0 は無視する)。</summary>
    private static int CompareNumbers(ReadOnlySpan<char> x, ReadOnlySpan<char> y)
    {
        x = x.TrimStart('0');
        y = y.TrimStart('0');
        return x.Length != y.Length ? x.Length.CompareTo(y.Length) : x.SequenceCompareTo(y);
    }
}
