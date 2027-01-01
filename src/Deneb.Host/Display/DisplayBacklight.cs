using System.Globalization;
using System.Text;

namespace Deneb.Host.Display;

/// <summary>Helligkeit des Displays.</summary>
public enum DisplayLevel
{
    /// <summary>Die Helligkeit, die vorher eingestellt war.</summary>
    Normal,

    /// <summary>Abgedunkelt (<c>Display:DimLevel</c>).</summary>
    Dimmed,

    /// <summary>So hell wie möglich (Diashow).</summary>
    Full,
}

/// <summary>
/// Hintergrundbeleuchtung des Displays am Pi (Linux: <c>/sys/class/backlight/&lt;Gerät&gt;/brightness</c>). Dunkelt ab,
/// stellt für die Diashow die volle Helligkeit ein und danach die vorherige wieder her; wann, entscheidet die Oberfläche im Kiosk.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><c>Display:DimLevel</c> (Standard 3): Am Waveshare 10,1″ DSI (0–255) ist 3 der kleinste Wert, bei dem man noch etwas
/// sieht; darunter ist es schwarz.</item>
/// <item><c>Display:BacklightPath</c> (Standard <c>/sys/class/backlight</c>); leer = Helligkeit nie ändern.</item>
/// <item>Beim Beenden wird es wieder hell – sonst merkte sich systemd-backlight beim Herunterfahren den dunklen Wert. Ist das
/// Display beim Start noch dunkel (Absturz), ebenso.</item>
/// </list>
/// Ohne regelbares Display (Entwicklung unter Windows, HDMI) passiert nichts.
/// </remarks>
public sealed partial class DisplayBacklight : IHostedService
{
    private readonly Lock _lock = new();
    private readonly ILogger<DisplayBacklight> _logger;
    private readonly string? _root;
    private readonly int _dimLevel;
    /// <summary>Helligkeit vor dem Abdunkeln bzw. vor der Diashow; <c>null</c> = unbekannt, dann gilt der Höchstwert.</summary>
    private int? _before;
    /// <summary>Zuletzt von Deneb eingestellter Wert; <c>null</c> = die Helligkeit ist normal.</summary>
    private int? _set;

    public DisplayBacklight(IConfiguration configuration, ILogger<DisplayBacklight> logger)
    {
        _logger = logger;
        _root = configuration["Display:BacklightPath"] ?? "/sys/class/backlight";
        _dimLevel = configuration.GetValue("Display:DimLevel", 3);
        if (_dimLevel < 0)
        {
            throw new InvalidOperationException("Display:DimLevel darf nicht negativ sein.");
        }
    }

    /// <summary>Es gibt ein Display mit regelbarer Helligkeit, und der Dienst darf sie ändern.</summary>
    public bool IsAvailable
    {
        get
        {
            lock (_lock)
            {
                try
                {
                    if (FindDevice() is not { } device)
                    {
                        return false;
                    }
                    using var probe = OpenForWrite(device);
                    return true;
                }
                catch (Exception ex) when (IsAccessError(ex))
                {
                    return false;
                }
            }
        }
    }

    /// <summary>Stellt die Helligkeit ein; <see cref="DisplayLevel.Normal"/> ist die vorherige. <c>false</c>, wenn das nicht möglich ist.</summary>
    public bool Set(DisplayLevel level)
    {
        lock (_lock)
        {
            try
            {
                if (FindDevice() is not { } device)
                {
                    return false;
                }
                var current = Read(device, "brightness");
                var untouched = current == _set; // sonst inzwischen von Hand verstellt
                if (level == DisplayLevel.Normal)
                {
                    if (untouched || current <= _dimLevel)
                    {
                        Write(device, _before ?? Read(device, "max_brightness"));
                    }
                    (_before, _set) = (null, null);
                    return true;
                }

                if (!untouched)
                {
                    _before = current > _dimLevel ? current : null; // dunkel ist nie der normale Zustand
                }
                var target = level == DisplayLevel.Full ? Read(device, "max_brightness") : Math.Min(_dimLevel, current);
                if (target != current)
                {
                    Write(device, target);
                }
                _set = target;
                return true;
            }
            catch (Exception ex) when (IsAccessError(ex))
            {
                LogFailed(ex);
                return false;
            }
        }
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        Set(DisplayLevel.Normal);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        Set(DisplayLevel.Normal);
        return Task.CompletedTask;
    }

    /// <summary>Jedes Mal neu suchen: Der Treiber kann erst nach dem Dienst bereit sein.</summary>
    private string? FindDevice() =>
        string.IsNullOrEmpty(_root) || !Directory.Exists(_root)
            ? null
            : Directory.EnumerateDirectories(_root)
                .Order(StringComparer.Ordinal)
                .FirstOrDefault(d => File.Exists(Path.Combine(d, "brightness")) && File.Exists(Path.Combine(d, "max_brightness")));

    private static int Read(string device, string file) =>
        int.Parse(File.ReadLines(Path.Combine(device, file)).FirstOrDefault() ?? "", CultureInfo.InvariantCulture);

    private static void Write(string device, int value)
    {
        using var stream = OpenForWrite(device);
        stream.Write(Encoding.ASCII.GetBytes($"{value.ToString(CultureInfo.InvariantCulture)}\n"));
    }

    /// <summary>Ungepuffert und ohne Kürzen: Der Kernel nimmt den Wert mit genau einem Schreibaufruf entgegen.</summary>
    private static FileStream OpenForWrite(string device) =>
        new(Path.Combine(device, "brightness"), FileMode.Open, FileAccess.Write, FileShare.ReadWrite, bufferSize: 0);

    private static bool IsAccessError(Exception ex) => ex is IOException or UnauthorizedAccessException or FormatException;

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Die Helligkeit des Displays lässt sich nicht ändern (Rechte siehe deploy/99-deneb-backlight.rules)")]
    private partial void LogFailed(Exception ex);
}
