using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Deneb.Plugins.Astro.StarMessenger;

/*
 * Nachrichten von StarMessenger („Send Data to StarBoard“). Vertrag: docs/api/starmessenger-ingest.md.
 * Alles nullable: Was fehlt, prüft Validate() und meldet es je Feld, statt dass das Lesen scheitert.
 */

internal sealed record IngestStatus(string Service, int ProtocolVersion);

/// <summary>Werte eines gespeicherten Light-Frames.</summary>
internal sealed record IngestImage
{
    [JsonConverter(typeof(InstantConverter))]
    public DateTimeOffset? ExposureStart { get; init; }

    [JsonConverter(typeof(InstantConverter))]
    public DateTimeOffset? ExposureEnd { get; init; }

    public string? TargetName { get; init; }
    public string? TargetRa { get; init; }
    public string? TargetDec { get; init; }
    public string? Filter { get; init; }
    public double? Duration { get; init; }
    public double? Hfr { get; init; }
    public int? Stars { get; init; }
    public double? RmsTotal { get; init; }
    public double? RmsRa { get; init; }
    public double? RmsDec { get; init; }
    public double? Mean { get; init; }
    public double? Median { get; init; }
    public double? Min { get; init; }
    public double? Max { get; init; }
    public double? StdDev { get; init; }
    public double? Mad { get; init; }
    public double? Temperature { get; init; }
    public double? SkyQuality { get; init; }
    public int? Bortle { get; init; }
    public int? FocuserPosition { get; init; }
    public double? RotatorPosition { get; init; }
    public double? RotatorMechPosition { get; init; }

    public Dictionary<string, string[]> Validate()
    {
        var errors = new IngestErrors();
        errors.Instant("exposureStart", ExposureStart);
        errors.Instant("exposureEnd", ExposureEnd);
        if (ExposureEnd < ExposureStart || ExposureEnd - ExposureStart > TimeSpan.FromDays(1))
        {
            errors.Add("exposureEnd", "Muss nach exposureStart liegen, höchstens einen Tag später.");
        }
        if (Duration < 0)
        {
            errors.Add("duration", "Darf nicht negativ sein.");
        }
        errors.Text("targetName", TargetName);
        errors.Text("targetRa", TargetRa);
        errors.Text("targetDec", TargetDec);
        errors.Text("filter", Filter);
        return errors.Result;
    }
}

/// <summary>Gesendete oder fehlgeschlagene StarMessage mit den erfüllten Bedingungen.</summary>
internal sealed record IngestMessage
{
    private static readonly string[] TriggerKinds = ["exposures", "condition", "instruction"];

    [JsonConverter(typeof(InstantConverter))]
    public DateTimeOffset? SentAt { get; init; }

    public Guid? ImageId { get; init; }
    public string? TriggerKind { get; init; }
    public string? Title { get; init; }
    public string? Detail { get; init; }
    public IReadOnlyList<string?>? Channels { get; init; }
    public bool Success { get; init; } = true;
    public IReadOnlyList<IngestCondition?>? Conditions { get; init; }

    public Dictionary<string, string[]> Validate()
    {
        var errors = new IngestErrors();
        errors.Instant("sentAt", SentAt);
        if (!TriggerKinds.Contains(TriggerKind))
        {
            errors.Add("triggerKind", $"Erlaubt: {string.Join(", ", TriggerKinds)}.");
        }
        errors.Text("title", Title, required: true);
        errors.Text("detail", Detail, max: 2000);
        if (Channels is { Count: > 10 })
        {
            errors.Add("channels", "Höchstens 10.");
        }
        foreach (var channel in Channels ?? [])
        {
            errors.Text("channels", channel, required: true);
        }
        errors.Conditions(Conditions);
        return errors.Result;
    }
}

/// <summary>Alle derzeit aktiven Bedingungen der „StarMessage bei Bedingung“-Trigger.</summary>
internal sealed record IngestConditions
{
    public IReadOnlyList<IngestCondition?>? Conditions { get; init; }

    public Dictionary<string, string[]> Validate()
    {
        var errors = new IngestErrors();
        if (Conditions is null)
        {
            errors.Add("conditions", "Fehlt (leere Liste = keine Bedingungen).");
        }
        errors.Conditions(Conditions);
        return errors.Result;
    }
}

/// <summary>Bedingung ohne Messwert: Der steht nur einmal im Bild, auf das die StarMessage verweist.</summary>
/// <param name="Channel">Kanal des Triggers; nur bei den aktiven Bedingungen.</param>
internal sealed record IngestCondition(
    string? Parameter, string? Operator, string? Value, int ConsecutiveCount = 1, string? Channel = null);

/// <summary>Sammelt Fehler je Feld für die 400-Antwort (ValidationProblem).</summary>
internal sealed class IngestErrors
{
    private const int MaxConditions = 50;
    private static readonly DateTimeOffset Earliest = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly string[] Operators = ["<", ">", "=", "≠"];

    public Dictionary<string, string[]> Result { get; } = new(StringComparer.Ordinal);

    public void Add(string field, string message) => Result.TryAdd(field, [message]);

    /// <remarks>Kein Vergleich mit der eigenen Uhr: Der Raspberry Pi hat keine gepufferte und kann nach dem Start falsch gehen.</remarks>
    public void Instant(string field, DateTimeOffset? value)
    {
        if (value is null)
        {
            Add(field, "Fehlt.");
        }
        else if (value < Earliest)
        {
            Add(field, "Liegt vor dem Jahr 2000.");
        }
    }

    public void Text(string field, string? value, bool required = false, int max = 200)
    {
        if (required && string.IsNullOrWhiteSpace(value))
        {
            Add(field, "Fehlt.");
        }
        else if (value?.Length > max)
        {
            Add(field, $"Höchstens {max} Zeichen.");
        }
    }

    public void Conditions(IReadOnlyList<IngestCondition?>? conditions)
    {
        if (conditions is { Count: > MaxConditions })
        {
            Add("conditions", $"Höchstens {MaxConditions}.");
            return;
        }
        for (var i = 0; i < (conditions?.Count ?? 0); i++)
        {
            var condition = conditions![i];
            Text($"conditions[{i}].parameter", condition?.Parameter, required: true);
            Text($"conditions[{i}].value", condition?.Value, required: true);
            Text($"conditions[{i}].channel", condition?.Channel);
            if (!Operators.Contains(condition?.Operator))
            {
                Add($"conditions[{i}].operator", $"Erlaubt: {string.Join(" ", Operators)}.");
            }
        }
    }
}

/// <summary>
/// ISO-8601-Zeitpunkt, nur mit <c>Z</c> oder Offset. Ohne Offset würde .NET die Zeitzone dieses Rechners annehmen,
/// nicht die des Absenders.
/// </summary>
internal sealed class InstantConverter : JsonConverter<DateTimeOffset?>
{
    public override DateTimeOffset? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String
            && reader.GetString() is { } text
            && HasOffset(text)
            && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var value))
        {
            return value.ToUniversalTime();
        }
        throw new JsonException("Zeitpunkt als ISO 8601 mit Z oder Offset angeben.");
    }

    public override void Write(Utf8JsonWriter writer, DateTimeOffset? value, JsonSerializerOptions options)
    {
        if (value is { } instant)
        {
            writer.WriteStringValue(instant);
        }
        else
        {
            writer.WriteNullValue();
        }
    }

    private static bool HasOffset(string text) =>
        text.EndsWith('Z') || (text.Length > 6 && text[^6] is '+' or '-' && text[^3] == ':' && text.Contains('T'));
}
