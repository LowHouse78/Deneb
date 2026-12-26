using System.Text.RegularExpressions;
using Deneb.Plugins.Auto.Model;
using Deneb.Plugins.Auto.Toyota.Dtos;

namespace Deneb.Plugins.Auto.Mapping;

/// <summary>
/// Übersetzt API-Codes in deutsche Texte. Neue Codes hier ergänzen; Unbekanntes fällt auf die API-Texte zurück.
/// </summary>
internal static partial class AutoLabels
{
    private sealed record NotificationLabel(string Title, NotificationKind Kind, string Icon, string? CategoryLabel);

    private static readonly Dictionary<string, NotificationLabel> NotificationLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        // Tippfehler "vehilcle" stammt aus der API; die korrigierte Schreibweise ist vorsorglich auch eingetragen.
        ["vehilclestatus_notification_charge_interrupted"] = new("Ladevorgang unterbrochen", NotificationKind.Charging, "charge", "Laden"),
        ["vehiclestatus_notification_charge_interrupted"] = new("Ladevorgang unterbrochen", NotificationKind.Charging, "charge", "Laden"),
        ["vehiclestatus_notification_charge_complete"] = new("Vollständig geladen", NotificationKind.Charging, "charge", "Laden"),
        ["vehiclestatus_alert_door_unlocked_multiple"] = new("Fahrzeug nicht verriegelt", NotificationKind.Warning, "unlock", null),
        ["vehiclestatus_alert_door_open_rear_back"] = new("Heckklappe geöffnet", NotificationKind.Warning, "rear", null),
        ["vehiclestatus_alert_door_open_driver"] = new("Fahrertür geöffnet", NotificationKind.Warning, "driver", null),
        ["vehiclestatus_alert_multipleitems"] = new("Mehrere Fahrzeugwarnungen", NotificationKind.Warning, "multi", null),
    };

    private static readonly Dictionary<string, (string Title, string ShortTitle)> WarningLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["TIRW"] = ("Reifendruck-Warnsystem", "Reifendruck"),
    };

    private static readonly Dictionary<string, string> WarningCategories = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Maintenance"] = "Wartung",
    };

    private static readonly Dictionary<string, string> ServiceCategories = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RPR"] = "Reparatur",
        ["VDE"] = "Fahrzeugübergabe", // vermutet (erster Eintrag bei 0 km), noch zu bestätigen
    };

    public static NotificationItem Notification(Notification n)
    {
        var apiTitle = string.IsNullOrWhiteSpace(n.Title) ? null : n.Title;
        var isRead = n.IsRead ?? false;

        if (n.MessageKey is { } key && NotificationLabels.TryGetValue(key, out var label))
        {
            var subtitle = label.CategoryLabel is null ? apiTitle : JoinNonEmpty(label.CategoryLabel, apiTitle);
            return new NotificationItem(n.MessageId, n.NotificationDate, label.Title, subtitle, label.Kind, label.Icon, isRead, n.MessageKey);
        }

        // Unbekannter Key: API-Titel + Text ohne VIN; Art grob aus der Kategorie.
        var (kind, icon) = n.Category switch
        {
            "ChargingAlert" => (NotificationKind.Charging, "charge"),
            "VehicleStatusAlert" => (NotificationKind.Warning, "multi"),
            _ => (NotificationKind.Info, "info"),
        };
        var message = StripVinPrefix(n.Message, n.Vin, n.Placeholders);
        return new NotificationItem(n.MessageId, n.NotificationDate, apiTitle ?? message ?? "Benachrichtigung",
            apiTitle is null ? null : message, kind, icon, isRead, n.MessageKey);
    }

    public static WarningItem Warning(VehicleWarning w)
    {
        var code = w.WngCode ?? "";
        var (title, shortTitle) = WarningLabels.TryGetValue(code, out var l)
            ? l
            : (w.WngDesc ?? code, w.WngDesc ?? code);
        var category = w.WngFilterType is { } f && WarningCategories.TryGetValue(f, out var c) ? c : w.WngFilterType;
        return new WarningItem(code, title, shortTitle, category, w.Severity, w.WngDcmTime);
    }

    public static ServiceItem Service(ServiceHistoryEntry e)
    {
        var title = e.ServiceCategory is { } c && ServiceCategories.TryGetValue(c, out var t) ? t : e.ServiceCategory ?? "Service";
        return new ServiceItem(e.ServiceDate, e.ServiceCategory, title, e.ServiceProvider, e.Mileage);
    }

    /// <summary>Entfernt das VIN-Präfix ("&lt;VIN&gt;: Ihr Fahrzeug …"), damit die VIN nicht in der UI landet.</summary>
    public static string? StripVinPrefix(string? message, string? vin, IReadOnlyList<string>? placeholders)
    {
        if (string.IsNullOrEmpty(message))
        {
            return message;
        }
        foreach (var candidate in (placeholders ?? []).Prepend(vin))
        {
            if (!string.IsNullOrEmpty(candidate) && message.StartsWith(candidate + ":", StringComparison.Ordinal))
            {
                return message[(candidate.Length + 1)..].TrimStart();
            }
        }
        var match = VinPrefix().Match(message);
        return match.Success ? message[match.Length..] : message;
    }

    private static string? JoinNonEmpty(params string?[] parts)
    {
        var present = parts.Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
        return present.Count == 0 ? null : string.Join(" · ", present);
    }

    [GeneratedRegex(@"^[A-Z0-9]{17}:\s*")]
    private static partial Regex VinPrefix();
}
