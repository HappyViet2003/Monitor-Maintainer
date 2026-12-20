using System.IO.Abstractions;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MonitorMaintainer.Core.Infrastructure;

/// <summary>Reads and writes the app's JSON files. Writes are atomic so a crash never leaves a half-written file.</summary>
public static class JsonFile
{
    public static JsonSerializerOptions Options { get; } = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Reads a file; returns <c>default</c> when it does not exist.</summary>
    /// <exception cref="InvalidDataException">The file exists but is not valid.</exception>
    public static T? Read<T>(IFileSystem fileSystem, string path)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        if (!fileSystem.File.Exists(path))
        {
            return default;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(fileSystem.File.ReadAllText(path), Options);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"{Path.GetFileName(path)} ist beschädigt.", ex);
        }
    }

    /// <summary>Writes via a temporary file and replaces the old file in one step (keeping a .bak copy).</summary>
    public static void WriteAtomic<T>(IFileSystem fileSystem, string path, T value)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            fileSystem.Directory.CreateDirectory(directory);
        }

        var temp = path + ".tmp";
        fileSystem.File.WriteAllText(temp, JsonSerializer.Serialize(value, Options));
        if (fileSystem.File.Exists(path))
        {
            fileSystem.File.Replace(temp, path, path + ".bak");
        }
        else
        {
            fileSystem.File.Move(temp, path);
        }
    }

    /// <summary>Moves a damaged file aside so the user's data is not lost; returns the new name.</summary>
    public static string MoveAside(IFileSystem fileSystem, string path, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        var target = $"{path}.defekt-{now:yyyyMMdd-HHmmss}";
        fileSystem.File.Move(path, target, overwrite: true);
        return target;
    }

    public static void Delete(IFileSystem fileSystem, string path)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        if (fileSystem.File.Exists(path))
        {
            fileSystem.File.Delete(path);
        }
    }
}
