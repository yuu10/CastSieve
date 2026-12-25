using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using SkiaSharp;

namespace CastSieve.Metadata;

/// <summary>
/// アルファチャンネルの最下位ビットに埋め込まれたメタデータ(ステルス PNGInfo)を読み取る。
/// 形式は NovelAI 公式の nai_meta.py と同じ: 左の列から順に、各列を上から下へ 1 画素 1 ビット(上位ビットが先)で、
/// 署名 15 バイト、本体のビット数(32 ビット、ビッグエンディアン)、本体(UTF-8。stealth_pngcomp なら gzip)と並ぶ。
/// </summary>
public static class StealthPngReader
{
    private const string CompressedSignature = "stealth_pngcomp"; // NovelAI はこちら
    private const string PlainSignature = "stealth_pnginfo";
    private const int SignatureBytes = 15;
    private const int HeaderBytes = SignatureBytes + 4;
    private const int MaxTextBytes = 64 * 1024 * 1024;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    /// <returns>埋め込まれたテキスト。埋め込みがない、または壊れていれば null。</returns>
    public static string? Read(string path)
    {
        if (!MayHaveAlpha(path)) return null;

        using var codec = SKCodec.Create(path);
        if (codec == null || codec.Info.AlphaType == SKAlphaType.Opaque) return null;

        // Premul で読むと RGB が変わるだけだが、余計な計算を避けるため Unpremul で読む
        var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        using var bitmap = new SKBitmap();
        if (!bitmap.TryAllocPixels(info)) return null;
        if (codec.GetPixels(info, bitmap.GetPixels()) != SKCodecResult.Success) return null;

        return Decode(bitmap.GetPixelSpan(), info.Width, info.Height, bitmap.RowBytes);
    }

    /// <summary>画像を展開する前に、アルファを持ちうる形式かどうかをファイルの先頭だけで判断する。</summary>
    private static bool MayHaveAlpha(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var head = new byte[26];
        if (!StreamUtil.TryFill(fs, head, head.Length)) return false;

        // PNG: IHDR のカラータイプが 4 (グレー + アルファ) か 6 (RGBA)
        if (head[0] == 0x89 && head.AsSpan(1, 3).SequenceEqual("PNG"u8))
            return head.AsSpan(12, 4).SequenceEqual("IHDR"u8) && head[25] is (4 or 6);

        // WebP: アルファの有無は展開時に SKCodec が判断する
        return head.AsSpan(0, 4).SequenceEqual("RIFF"u8) && head.AsSpan(8, 4).SequenceEqual("WEBP"u8);
    }

    private static string? Decode(ReadOnlySpan<byte> rgba, int width, int height, int rowBytes)
    {
        long capacity = (long)width * height / 8;
        if (capacity < HeaderBytes) return null;

        var header = ReadBytes(rgba, height, rowBytes, 0, HeaderBytes);
        string signature = Encoding.Latin1.GetString(header, 0, SignatureBytes);
        if (signature is not (CompressedSignature or PlainSignature)) return null;

        long length = BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(SignatureBytes)) / 8;
        if (length == 0 || length > capacity - HeaderBytes || length > MaxTextBytes) return null;

        var body = ReadBytes(rgba, height, rowBytes, HeaderBytes, (int)length);
        try
        {
            return StrictUtf8.GetString(signature == CompressedSignature ? Gunzip(body) : body);
        }
        catch (Exception ex) when (ex is InvalidDataException or DecoderFallbackException)
        {
            return null; // 画像の編集などで壊れている
        }
    }

    private static byte[] ReadBytes(ReadOnlySpan<byte> rgba, int height, int rowBytes, int offset, int count)
    {
        var result = new byte[count];
        long first = (long)offset * 8;
        int x = (int)(first / height), y = (int)(first % height);
        for (int i = 0; i < count; i++)
        {
            int value = 0;
            for (int bit = 0; bit < 8; bit++)
            {
                value = (value << 1) | (rgba[y * rowBytes + x * 4 + 3] & 1);
                if (++y == height)
                {
                    y = 0;
                    x++;
                }
            }
            result[i] = (byte)value;
        }
        return result;
    }

    private static byte[] Gunzip(byte[] data)
    {
        using var gzip = new GZipStream(new MemoryStream(data), CompressionMode.Decompress);
        using var output = new MemoryStream();
        var buffer = new byte[81920];
        int n;
        while ((n = gzip.Read(buffer)) > 0)
        {
            if (output.Length + n > MaxTextBytes) throw new InvalidDataException("展開後のサイズが大きすぎます");
            output.Write(buffer, 0, n);
        }
        return output.ToArray();
    }
}
