using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using CastSieve.Metadata;
using SkiaSharp;

namespace CastSieve.Tests;

public class StealthPngTests
{
    private const string Comment = """
        {"prompt":"1girl, base","uc":"lowres","v4_prompt":{"caption":{"base_caption":"1girl, base","char_captions":[{"char_caption":"rem (re:zero)"}]}}}
        """;

    private static string NovelAiJson() => JsonSerializer.Serialize(new Dictionary<string, string>
    {
        ["Description"] = "1girl, base",
        ["Software"] = "NovelAI",
        ["Source"] = "NovelAI Diffusion V4",
        ["Comment"] = Comment,
    });

    [Fact]
    public void Reads_novelai_metadata_from_the_alpha_channel()
    {
        var info = Extract(Image(Payload("stealth_pngcomp", Gzip(NovelAiJson()))));
        Assert.Equal("novelai-stealth", info.Source);
        Assert.True(info.HasMetadata);
        Assert.Contains("rem (re:zero)", info.Prompt);
        Assert.DoesNotContain("lowres", info.Prompt);
    }

    [Fact]
    public void Reads_lossless_webp()
    {
        var info = Extract(Image(Payload("stealth_pngcomp", Gzip(NovelAiJson())), webp: true), ".webp");
        Assert.Equal("novelai-stealth", info.Source);
    }

    [Fact]
    public void Reads_uncompressed_a1111_parameters()
    {
        const string text = "rem (re:zero), 日本語\nNegative prompt: bad hands\nSteps: 20";
        var info = Extract(Image(Payload("stealth_pnginfo", Encoding.UTF8.GetBytes(text))));
        Assert.Equal("a1111-stealth", info.Source);
        Assert.Equal("rem (re:zero), 日本語", info.Prompt);
    }

    [Fact]
    public void Normal_metadata_takes_priority()
    {
        // 署名と IHDR (8 + 25 バイト) の直後に tEXt チャンクを差し込む
        byte[] png = Image(Payload("stealth_pngcomp", Gzip(NovelAiJson())));
        byte[] fake = PromptExtractorTests.FakePng(("parameters", "frieren\nSteps: 1"));
        byte[] chunk = fake[8..^12];
        var info = Extract(png[..33].Concat(chunk).Concat(png[33..]).ToArray());
        Assert.Equal("a1111", info.Source);
        Assert.Equal("frieren", info.Prompt);
    }

    [Fact]
    public void Images_without_valid_stealth_data_have_no_metadata()
    {
        byte[] gzip = Gzip(NovelAiJson());
        byte[] tooLong = Payload("stealth_pngcomp", gzip);
        BinaryPrimitives.WriteUInt32BigEndian(tooLong.AsSpan(15), uint.MaxValue);
        byte[] broken = Payload("stealth_pngcomp", gzip);
        broken[60] ^= 0xFF;

        foreach (var payload in new[] { Array.Empty<byte>(), tooLong, broken, Payload("stealth_pngcomp", Array.Empty<byte>()) })
            Assert.Equal(PromptInfo.None, Extract(Image(payload)).Source);

        Assert.Equal(PromptInfo.None, Extract(Image(Array.Empty<byte>(), width: 3, height: 3)).Source); // 署名より小さい画像
    }

    private static byte[] Gzip(string text)
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Optimal))
            gzip.Write(Encoding.UTF8.GetBytes(text));
        return output.ToArray();
    }

    private static byte[] Payload(string signature, byte[] body)
    {
        var length = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(length, (uint)body.Length * 8);
        return Encoding.ASCII.GetBytes(signature).Concat(length).Concat(body).ToArray();
    }

    /// <summary>公式の nai_meta_writer.py と同じ並び(列ごとに上から下、上位ビットが先、残りのアルファは 255)で書き込む。</summary>
    private static byte[] Image(byte[] payload, bool webp = false, int width = 96, int height = 61)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        bitmap.Erase(new SKColor(200, 120, 40, 255));
        Assert.True(payload.Length * 8 <= width * height);
        for (int i = 0; i < payload.Length * 8; i++)
        {
            int bit = (payload[i / 8] >> (7 - i % 8)) & 1;
            bitmap.SetPixel(i / height, i % height, new SKColor(200, 120, 40, (byte)(254 | bit)));
        }
        if (!webp)
        {
            using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
            return png.ToArray();
        }
        using var pixmap = bitmap.PeekPixels();
        using var data = pixmap.Encode(new SKWebpEncoderOptions(SKWebpEncoderCompression.Lossless, 100));
        return data!.ToArray();
    }

    private static PromptInfo Extract(byte[] bytes, string extension = ".png")
    {
        string path = Path.Combine(Path.GetTempPath(), $"cs_stealth_{Guid.NewGuid():N}{extension}");
        File.WriteAllBytes(path, bytes);
        try
        {
            return PromptExtractor.Extract(path);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
