namespace FocusTimer.Core;

/// <summary>Rutas de los datos del usuario. Por defecto %LOCALAPPDATA%\FocusTimer (nunca dentro del repo).</summary>
public sealed class DataPaths(string root)
{
    public string Root { get; } = root;
    public string SessionsCsv => Path.Combine(Root, "sessions.csv");
    public string SettingsJson => Path.Combine(Root, "settings.json");
    public string CheckpointJson => Path.Combine(Root, "current.json");
    /// <summary>Respaldo si sessions.csv está bloqueado (p. ej. abierto en Excel). Se fusiona después.</summary>
    public string PendingCsv => Path.Combine(Root, "sessions.pending.csv");

    /// <summary>
    /// Windows: %LOCALAPPDATA%\FocusTimer. Linux: ~/.local/share/FocusTimer (o $XDG_DATA_HOME).
    /// "Create" importa: sin él, .NET devuelve "" si la carpeta base aún no existe (cuenta nueva en Linux)
    /// y los datos acabarían en la carpeta actual.
    /// </summary>
    public static DataPaths Default()
    {
        var baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create);
        if (!Path.IsPathRooted(baseDir))
            baseDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share");
        if (!Path.IsPathRooted(baseDir))
            throw new InvalidOperationException("Couldn't find a folder for user data (HOME not set?).");
        return new(Path.Combine(baseDir, "FocusTimer"));
    }

    public void EnsureExists() => Directory.CreateDirectory(Root);
}
