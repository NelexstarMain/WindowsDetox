namespace Blocker.Setup;

/// <summary>Progress of a quiet run: written to the console and appended to <c>setup.log</c> in the service's log directory.</summary>
internal static class SetupLog
{
    private static readonly string LogDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "WindowsDetox", "logs");

    public static void Write(string message)
    {
        Console.WriteLine(message);
        try
        {
            _ = Directory.CreateDirectory(LogDirectory);
            File.AppendAllText(Path.Combine(LogDirectory, "setup.log"), $"{DateTimeOffset.Now:u} {message}{Environment.NewLine}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"The setup log could not be written: {ex.Message}");
        }
    }
}
