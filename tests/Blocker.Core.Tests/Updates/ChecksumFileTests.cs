using System.Text;
using Blocker.Core.Updates;

namespace Blocker.Core.Tests.Updates;

public sealed class ChecksumFileTests
{
    private const string Hash = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";

    [Theory]
    [InlineData(Hash + "  WindowsDetox-Setup.exe\n")]
    [InlineData(Hash + "  WindowsDetox-Setup.exe")]
    [InlineData(Hash + " *WindowsDetox-Setup.exe\r\n")]
    [InlineData(Hash + "\n")]
    [InlineData(Hash)]
    [InlineData("﻿" + Hash + "  WindowsDetox-Setup.exe\n")]
    public void A_sha256sum_line_yields_the_hash(string text)
    {
        Assert.True(ChecksumFile.TryParse(text, "WindowsDetox-Setup.exe", out string hash));

        Assert.Equal(Hash, hash);
    }

    [Fact]
    public void Upper_case_hex_is_normalized()
    {
        Assert.True(ChecksumFile.TryParse(Hash.ToUpperInvariant() + "  WindowsDetox-Setup.exe", "WindowsDetox-Setup.exe", out string hash));

        Assert.Equal(Hash, hash);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \n")]
    [InlineData("ba7816bf  WindowsDetox-Setup.exe")]
    [InlineData("zz7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad  WindowsDetox-Setup.exe")]
    [InlineData(Hash + "  Other.exe")]
    [InlineData(Hash + "  WindowsDetox-Setup.exe\n" + Hash + "  WindowsDetox-Setup.exe")]
    [InlineData(Hash + "  WindowsDetox-Setup.exe extra")]
    public void Anything_but_one_matching_line_is_rejected(string text)
    {
        Assert.False(ChecksumFile.TryParse(text, "WindowsDetox-Setup.exe", out _));
    }

    [Fact]
    public void The_hash_of_a_stream_is_lower_case_hex_sha256()
    {
        using var stream = new MemoryStream(Encoding.ASCII.GetBytes("abc"));

        Assert.Equal(Hash, ChecksumFile.Compute(stream));
    }

    [Fact]
    public void The_hash_covers_the_stream_from_its_start()
    {
        using var stream = new MemoryStream(Encoding.ASCII.GetBytes("abc"));
        _ = stream.Seek(0, SeekOrigin.End);

        Assert.Equal(Hash, ChecksumFile.Compute(stream));
    }
}
