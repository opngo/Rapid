namespace Rapid.Core;

/// <summary>Only offer transformations applicable to the input family; decoding may still fail.</summary>
public static class ConversionCatalog
{
    private static readonly HashSet<string> Video = new(".mp4 .mkv .webm .mov .avi .m4v .wmv .flv .ts .mts .mpeg .mpg .ogv".Split(' '));
    private static readonly HashSet<string> Audio = new(".mp3 .m4a .aac .flac .wav .ogg .opus .wma .aiff .alac".Split(' '));
    private static readonly HashSet<string> Images = new(".png .jpg .jpeg .webp .bmp .tif .tiff .gif .avif .heic".Split(' '));
    private static readonly HashSet<string> Documents = new(".pdf .txt .md .json .csv .xml .html .htm .log .docx .xlsx .pptx .srt .vtt .yaml .yml .tex .bib".Split(' '));
    public static bool RequiresFfmpeg(ConversionTarget target) => target is not (ConversionTarget.Gzip or ConversionTarget.Zip or ConversionTarget.Gunzip);
    public static IReadOnlyList<ConversionTarget> ForFile(string path)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        ConversionTarget[] choices = Video.Contains(extension)
            ? [ConversionTarget.Mp4, ConversionTarget.Mp4Remux, ConversionTarget.MkvRemux, ConversionTarget.Webm, ConversionTarget.Mp3, ConversionTarget.M4a, ConversionTarget.Flac, ConversionTarget.Wav, ConversionTarget.Opus]
            : Audio.Contains(extension) ? [ConversionTarget.Mp3, ConversionTarget.M4a, ConversionTarget.Flac, ConversionTarget.Wav, ConversionTarget.Opus]
            : Images.Contains(extension) ? [ConversionTarget.Png, ConversionTarget.Jpeg, ConversionTarget.Webp, ConversionTarget.Bmp, ConversionTarget.Tiff]
            : extension == ".gz" ? [ConversionTarget.Gunzip]
            : Documents.Contains(extension) ? [ConversionTarget.Zip, ConversionTarget.Gzip] : [];
        return choices.Where(target => MediaConverter.ExtensionFor(target) != extension || target is ConversionTarget.Mp4Remux or ConversionTarget.MkvRemux or ConversionTarget.Gunzip).ToArray();
    }
}
