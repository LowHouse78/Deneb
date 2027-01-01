namespace Deneb.Host.Display;

/// <summary>
/// Ordner mit den Bildern der Diashow: <c>Slideshow:Path</c> (Standard <c>data/bilder</c>, relativ zum Content-Root; auf dem Pi
/// <c>/srv/deneb/bilder</c>), auch in Unterordnern. Gelesen wird er bei jeder Anfrage, neue Bilder erscheinen also ohne Neustart.
/// </summary>
public sealed partial class SlideshowFolder
{
    /// <summary>Formate, die Chromium anzeigt (kein HEIC). Bewusst ohne SVG: Das könnte Skripte enthalten.</summary>
    private static readonly Dictionary<string, string> ContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".webp"] = "image/webp",
        [".avif"] = "image/avif",
        [".gif"] = "image/gif",
        [".bmp"] = "image/bmp",
    };

    /// <summary>Verknüpfungen bleiben außen vor, damit nichts außerhalb des Ordners ausgeliefert wird.</summary>
    private static readonly EnumerationOptions Options = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint,
    };

    private readonly ILogger<SlideshowFolder> _logger;

    public SlideshowFolder(IConfiguration configuration, IHostEnvironment environment, ILogger<SlideshowFolder> logger)
    {
        _logger = logger;
        var path = configuration["Slideshow:Path"];
        FullPath = Path.GetFullPath(string.IsNullOrWhiteSpace(path) ? "data/bilder" : path, environment.ContentRootPath);
    }

    public string FullPath { get; }

    /// <summary>Alle Bilder als Pfad relativ zum Ordner, mit <c>/</c> getrennt; leer, wenn es den Ordner nicht gibt.</summary>
    public IReadOnlyList<string> List()
    {
        try
        {
            return Directory.Exists(FullPath)
                ? [.. Directory.EnumerateFiles(FullPath, "*", Options)
                    .Where(f => ContentTypes.ContainsKey(Path.GetExtension(f)))
                    .Select(f => Path.GetRelativePath(FullPath, f).Replace(Path.DirectorySeparatorChar, '/'))
                    .Order(StringComparer.Ordinal)]
                : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogUnreadable(ex, FullPath);
            return [];
        }
    }

    /// <summary>Öffnet ein Bild aus <see cref="List"/>; <c>null</c>, wenn es nicht dazugehört oder nicht lesbar ist.</summary>
    public (Stream Content, string ContentType)? Open(string name)
    {
        // Nur genau die aufgelisteten Namen: So führt kein „..“ aus dem Ordner hinaus.
        if (!List().Contains(name, StringComparer.Ordinal))
        {
            return null;
        }
        try
        {
            return (File.OpenRead(Path.Combine(FullPath, name)), ContentTypes[Path.GetExtension(name)]);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogUnreadable(ex, name);
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Diashow: {Path} ist nicht lesbar")]
    private partial void LogUnreadable(Exception ex, string path);
}
