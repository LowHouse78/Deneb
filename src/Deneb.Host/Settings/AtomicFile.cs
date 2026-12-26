namespace Deneb.Host.Settings;

/// <summary>Schreibt Dateien so, dass nach einem Absturz oder Stromausfall die alte oder die neue Fassung da ist, nie eine halbe.</summary>
internal static class AtomicFile
{
    /// <summary>
    /// Schreibt in eine temporäre Datei daneben, bringt sie auf den Datenträger und benennt sie dann um.
    /// </summary>
    /// <param name="unixMode">Rechte unter Linux, gesetzt schon beim Anlegen (nie kurzzeitig offen); <c>null</c> = umask.</param>
    public static void Write(string path, ReadOnlySpan<byte> bytes, UnixFileMode? unixMode = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.Delete(temp);
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
        if (unixMode is { } mode && !OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = mode;
        }
        using (var stream = new FileStream(temp, options))
        {
            stream.Write(bytes);
            stream.Flush(flushToDisk: true); // SD-Karte: bei Stromausfall lieber alte als halbe Datei
        }
        File.Move(temp, path, overwrite: true);
    }
}
