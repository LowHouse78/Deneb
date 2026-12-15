namespace Deneb.Plugins.Abstractions;

/// <summary>
/// Größe einer Kachel im Startbildschirm-Grid (4 Spalten × 2 Zeilen).
/// Wird als String an das Frontend gesendet ("Large2x2" …).
/// </summary>
public enum TileSize
{
    /// <summary>1 Spalte × 1 Zeile.</summary>
    Small1x1,

    /// <summary>2 Spalten × 1 Zeile.</summary>
    Wide2x1,

    /// <summary>2 Spalten × 2 Zeilen.</summary>
    Large2x2,
}
