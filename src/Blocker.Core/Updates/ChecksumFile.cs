using System.Security.Cryptography;

namespace Blocker.Core.Updates;

/// <summary>The <c>sha256sum</c> file published next to the installer, and hashing of the installer itself.</summary>
internal static class ChecksumFile
{
    private const int HashLength = 64;

    public static bool TryParse(string text, string fileName, out string hash)
    {
        hash = string.Empty;
        string[] lines = text.TrimStart('﻿').Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length != 1)
        {
            return false;
        }

        string[] fields = lines[0].Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (fields.Length is < 1 or > 2
            || fields[0].Length != HashLength
            || !fields[0].All(char.IsAsciiHexDigit)
            || (fields.Length == 2 && !string.Equals(fields[1].TrimStart('*'), fileName, StringComparison.Ordinal)))
        {
            return false;
        }

        hash = fields[0].ToLowerInvariant();
        return true;
    }

    public static string Compute(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (stream.CanSeek)
        {
            stream.Position = 0;
        }

        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }
}
