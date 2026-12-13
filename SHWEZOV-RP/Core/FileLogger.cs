using System;
using System.IO;
using System.Text;

namespace SHWEZOV.RP.Core;

/// <summary>
/// Small synchronous file logger. Writes to the GTA V root folder so the
/// complete startup and iFruit diagnostics can be retrieved from one file.
/// </summary>
public static class FileLogger
{
    private static readonly object Gate = new();
    private static readonly UTF8Encoding Utf8 = new(false);
    private static string? _path;
    private static bool _initialized;

    public static string LogPath => _path ?? "(logger not initialized)";

    public static void Initialize(string scriptDirectory)
    {
        lock (Gate)
        {
            if (_initialized) return;
            try
            {
                string root = FindGameRoot(scriptDirectory);
                Directory.CreateDirectory(root);
                _path = Path.Combine(root, "SHWEZOV-RP.log");
                _initialized = true;
                WriteLocked("BOOT", "Logger started");
                WriteLocked("BOOT", "Log path: " + _path);
                WriteLocked("BOOT", "Script directory: " + scriptDirectory);
                WriteLocked("BOOT", "Resolved game root: " + root);
            }
            catch (Exception ex)
            {
                try
                {
                    Directory.CreateDirectory(scriptDirectory);
                    _path = Path.Combine(scriptDirectory, "SHWEZOV-RP.log");
                    _initialized = true;
                    WriteLocked("ERROR", "Could not create log in GTA root; using script directory. " + ex);
                }
                catch
                {
                    _path = null;
                    _initialized = true;
                }
            }
        }
    }

    public static void Info(string category, string message)
    {
        lock (Gate)
        {
            if (!_initialized || string.IsNullOrEmpty(_path)) return;
            try
            {
                RotateIfNeeded();
                WriteLocked(category, message);
            }
            catch { }
        }
    }

    public static void Error(string category, string message, Exception ex)
    {
        Info(category, message + Environment.NewLine + ex);
    }

    private static void WriteLocked(string category, string message)
    {
        if (string.IsNullOrEmpty(_path)) return;
        string line = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff") +
                      "Z [" + category + "] " + message + Environment.NewLine;
        File.AppendAllText(_path, line, Utf8);
    }

    private static void RotateIfNeeded()
    {
        if (string.IsNullOrEmpty(_path) || !File.Exists(_path)) return;
        var info = new FileInfo(_path);
        if (info.Length < 2 * 1024 * 1024) return;
        string old = _path + ".old";
        if (File.Exists(old)) File.Delete(old);
        File.Move(_path, old);
        WriteLocked("LOG", "Previous log rotated to " + old);
    }

    private static string FindGameRoot(string scriptDirectory)
    {
        var current = new DirectoryInfo(Path.GetFullPath(scriptDirectory));
        for (int i = 0; current != null && i < 10; i++, current = current.Parent)
        {
            if (string.Equals(current.Name, "mods", StringComparison.OrdinalIgnoreCase) &&
                current.Parent != null)
                return current.Parent.FullName;

            if (string.Equals(current.Name, "GTAV", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(current.Name, "GTA5", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(current.Name, "Grand Theft Auto V", StringComparison.OrdinalIgnoreCase))
                return current.FullName;
        }

        return Path.GetFullPath(Path.Combine(scriptDirectory, "..", "..", ".."));
    }
}
