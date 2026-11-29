using System.Text.Json;

namespace Blocker.UI.Services;

/// <summary>Persists the order in which the user arranged the apps of the App limits list.</summary>
internal interface IAppOrderStore
{
    /// <summary>Reads the saved order.</summary>
    /// <returns>The app keys in display order; empty when nothing usable was saved.</returns>
    IReadOnlyList<string> Load();

    /// <summary>Replaces the saved order.</summary>
    /// <param name="keys">The app keys in display order.</param>
    /// <exception cref="IOException">The order could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The location is not writable.</exception>
    void Save(IReadOnlyList<string> keys);
}

/// <summary>Stores the app order as a JSON list in the user's local application data.</summary>
/// <param name="path">Full path of the JSON file.</param>
internal sealed class AppOrderStore(string path) : IAppOrderStore
{
    /// <summary>Gets <c>%LOCALAPPDATA%\WindowsDetox\app-order.json</c>.</summary>
    public static string DefaultPath { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WindowsDetox", "app-order.json");

    /// <inheritdoc />
    public IReadOnlyList<string> Load()
    {
        try
        {
            return File.Exists(path)
                ? [.. (JsonSerializer.Deserialize<string[]>(File.ReadAllBytes(path)) ?? []).Where(k => !string.IsNullOrWhiteSpace(k)).Distinct(StringComparer.Ordinal)]
                : [];
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <inheritdoc />
    public void Save(IReadOnlyList<string> keys)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(keys));
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            File.Delete(temp);
        }
    }
}
