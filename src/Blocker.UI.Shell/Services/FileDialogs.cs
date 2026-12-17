using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace Blocker.UI.Services;

/// <summary>File pickers of the platform, shown over the main window. Both block the caller on a nested dispatcher frame until the user decides.</summary>
internal sealed class FileDialogs : IFileDialogs
{
    /// <inheritdoc />
    public string? PickSavePath(string suggestedFileName, string filter)
    {
        if (MainWindowAccess.Current?.StorageProvider is not { CanSave: true } storage)
        {
            return null;
        }

        FilePickerSaveOptions options = new()
        {
            SuggestedFileName = suggestedFileName,
            FileTypeChoices = ParseFilter(filter),
            DefaultExtension = DefaultExtension(filter),
            ShowOverwritePrompt = true,
        };
        return Wait(storage.SaveFilePickerAsync(options))?.TryGetLocalPath();
    }

    /// <inheritdoc />
    public string? PickOpenPath(string filter)
    {
        if (MainWindowAccess.Current?.StorageProvider is not { CanOpen: true } storage)
        {
            return null;
        }

        FilePickerOpenOptions options = new() { AllowMultiple = false, FileTypeFilter = ParseFilter(filter) };
        return Wait(storage.OpenFilePickerAsync(options)).FirstOrDefault()?.TryGetLocalPath();
    }

    /// <summary>Converts a Win32 filter string such as <c>ZIP archive|*.zip</c> into picker file types.</summary>
    /// <param name="filter">Pairs of description and semicolon-separated patterns, joined by <c>|</c>.</param>
    /// <returns>The file types.</returns>
    internal static IReadOnlyList<FilePickerFileType> ParseFilter(string filter)
    {
        string[] parts = filter.Split('|');
        List<FilePickerFileType> types = [];
        for (int i = 0; i + 1 < parts.Length; i += 2)
        {
            types.Add(new FilePickerFileType(parts[i]) { Patterns = [.. parts[i + 1].Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)] });
        }

        return types;
    }

    private static string? DefaultExtension(string filter) =>
        ParseFilter(filter).FirstOrDefault()?.Patterns?.FirstOrDefault(p => p.StartsWith("*.", StringComparison.Ordinal) && !p.EndsWith(".*", StringComparison.Ordinal))?[2..];

    private static T Wait<T>(Task<T> task)
    {
        DispatcherFrame frame = new();
        _ = task.ContinueWith(_ => frame.Continue = false, TaskScheduler.Default);
        Dispatcher.UIThread.PushFrame(frame);
        return task.GetAwaiter().GetResult();
    }
}
