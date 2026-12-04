using System.Runtime.InteropServices.JavaScript;
using FocusTimer.Core;

namespace FocusTimer.Web;

/// <summary>
/// En el navegador, .NET tiene un sistema de archivos en memoria. FocusTimer.Core sigue escribiendo
/// sessions.csv, settings.json y current.json ahí, y esta clase copia cada archivo que cambie a
/// localStorage (y al abrir, al revés). Así Core funciona sin cambios y los datos sobreviven al cerrar.
/// </summary>
internal static partial class Storage
{
    private const string Prefix = "focustimer/";
    private const string LiveKey = Prefix + "live.json";

    [JSImport("storage.get", "main.js")] private static partial string? Get(string key);
    [JSImport("storage.set", "main.js")] private static partial bool Set(string key, string value);
    [JSImport("storage.remove", "main.js")] private static partial void Remove(string key);

    private static readonly Dictionary<string, (long Length, DateTime Written, string? Text)> Known = [];
    private static string? _live;

    private static IEnumerable<string> Files(DataPaths p) => [p.SessionsCsv, p.SettingsJson, p.CheckpointJson, p.PendingCsv];

    /// <summary>Copia los archivos guardados en el navegador a la carpeta de datos (en memoria).</summary>
    public static void Load(DataPaths paths)
    {
        paths.EnsureExists();
        foreach (var path in Files(paths))
        {
            string? text = Get(Prefix + Path.GetFileName(path));
            if (text is not null) File.WriteAllText(path, text);
            Known[path] = Signature(path, text);
        }
        _live = Get(LiveKey);
    }

    /// <summary>Lo que estaba en marcha al cerrar la pestaña (pomodoro y timers).</summary>
    public static LiveState? LoadLive() => LiveState.FromJson(_live);

    /// <summary>Guarda en el navegador lo que cambió. Devuelve un error si el navegador no deja guardar.</summary>
    public static string? Flush(DataPaths paths, LiveState live)
    {
        string? error = null;
        foreach (var path in Files(paths))
        {
            var info = new FileInfo(path);
            var old = Known.GetValueOrDefault(path);
            if (!info.Exists)
            {
                if (old.Text is not null) Remove(Prefix + info.Name);
                Known[path] = default;
                continue;
            }
            if (old.Text is not null && old.Length == info.Length && old.Written == info.LastWriteTimeUtc) continue;
            string text = File.ReadAllText(path);
            if (text == old.Text) { Known[path] = Signature(path, text); continue; }
            if (Set(Prefix + info.Name, text)) Known[path] = Signature(path, text);
            else error = "This browser didn't let FocusTimer save (storage full or blocked). Export sessions.csv to keep a copy.";
        }

        string? json = live.IsEmpty ? null : live.ToJson();
        if (json != _live)
        {
            if (json is null) Remove(LiveKey);
            else if (!Set(LiveKey, json)) error ??= "This browser didn't let FocusTimer save what is running.";
            _live = json;
        }
        return error;
    }

    private static (long, DateTime, string?) Signature(string path, string? text)
    {
        var info = new FileInfo(path);
        return info.Exists ? (info.Length, info.LastWriteTimeUtc, text) : default;
    }
}
