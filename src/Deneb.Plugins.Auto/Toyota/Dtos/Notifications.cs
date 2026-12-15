namespace Deneb.Plugins.Auto.Toyota.Dtos;

/// <summary>
/// Gruppe von Benachrichtigungen. <c>GET /v2/notification/history</c> liefert in <c>payload</c> eine
/// Liste solcher Gruppen; <see cref="IToyotaApiClient.GetNotificationsAsync"/> fasst sie zusammen.
/// </summary>
internal sealed record NotificationGroup(IReadOnlyList<Notification>? Notifications);

/// <param name="Title">z. B. "Fahrzeugstatus", "Fernzugriff".</param>
/// <param name="Message">Deutscher Text mit VIN-Präfix, z. B. "&lt;VIN&gt;: Ihr Fahrzeug ist nicht verriegelt."</param>
/// <param name="MessageKey">
/// Schlüssel für das Mapping in der UI, z. B. "vehiclestatus_alert_door_unlocked_multiple".
/// Achtung Tippfehler im Original: "vehilclestatus_notification_charge_interrupted".
/// </param>
/// <param name="Category">z. B. "ChargingAlert", "VehicleStatusAlert".</param>
/// <param name="Vin">Kann <c>null</c> sein.</param>
public sealed record Notification(
    string? MessageId,
    string? Title,
    string? Message,
    string? MessageKey,
    IReadOnlyList<string>? Placeholders,
    bool? IsRead,
    DateTimeOffset? NotificationDate,
    DateTimeOffset? ReadTimestamp,
    string? Category,
    string? DisplayCategory,
    string? Type,
    string? Vin,
    string? IconUrl);
