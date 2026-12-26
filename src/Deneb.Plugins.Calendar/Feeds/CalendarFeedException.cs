namespace Deneb.Plugins.Calendar.Feeds;

/// <summary>
/// Ein Kalender ließ sich nicht abrufen oder lesen. Die Meldung steht in der Oberfläche und im Protokoll und enthält
/// daher nie die Adresse oder Inhalte des Kalenders.
/// </summary>
public sealed class CalendarFeedException(string message, Exception? innerException = null) : Exception(message, innerException);
