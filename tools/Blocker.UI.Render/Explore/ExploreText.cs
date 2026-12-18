using System.Text;

namespace Blocker.UI.Render.Explore;

/// <summary>What kind of text a generated string is, so the action log tells why a field received it.</summary>
internal enum TextKind
{
    Domain,
    Wildcard,
    Duplicate,
    Empty,
    Whitespace,
    Long,
    Unicode,
    Emoji,
    Number,
    OutOfRange,
    Words,
    Path,
    Markup,
}

/// <summary>What a text field expects, derived from its placeholder or name.</summary>
internal enum TextHint
{
    Any,
    Domain,
    Number,
}

/// <summary>Rule-based, seeded text for the fields the explorer types into: valid input most of the time, hostile input often enough to matter.</summary>
internal sealed class ExploreText
{
    public const int LongLength = 300;

    private static readonly string[] Subdomains = ["news", "blog", "mail", "video", "shop", "forum", "docs", "play", "feed", "social", "app", "m"];
    private static readonly string[] Names = ["example", "daily", "focus", "wiki", "stream", "chat", "mirror", "arcade", "tube", "scroll"];
    private static readonly string[] Suffixes = ["com", "org", "net", "io", "dev", "co.uk", "pl", "xyz"];
    private static readonly string[] Words = ["Deep work", "Write report", "Gym", "Read chapter 4", "Plan the week", "Call Anna", "Review PR", "Budget", "Inbox zero", "Lunch"];
    private static readonly string[] Unicode = ["zażółć gęślą jaźń", "Ünïcödé – naïve café", "日本語のテキスト", "Привет мир", "مرحبا", "e\u0301 combining", "\u202Eright-to-left", "tab\there"];
    private static readonly string[] Emoji = ["🔥🔥🔥", "focus 🧘‍♀️ time", "👨‍👩‍👧‍👦", "🇵🇱", "a😀b😀c"];
    private static readonly string[] Numbers = ["0", "1", "5", "25", "59", "60", "720", "1440", "99999", "-1", "-100", "2147483648", "3.5", "1e9", "abc", "０１２"];
    private static readonly string[] Paths = [@"C:\Windows\System32\notepad.exe", @"\\server\share\file.txt", "../../etc/passwd", "C:\\", "~/notes"];
    private static readonly string[] Markup = ["<b>bold</b>", "{0} {1}", "<script>alert(1)</script>", "line one\nline two", "%s %d", "' OR 1=1 --", "[link](http://x)"];

    private readonly Random _random;
    private string? _lastDomain;

    public ExploreText(Random random) => _random = random;

    /// <summary>Gets the last valid-looking domain generated, which the duplicate rule types again.</summary>
    public string? LastDomain => _lastDomain;

    /// <summary>Creates the next text for a field.</summary>
    /// <param name="hint">What the field expects.</param>
    /// <returns>The kind of text and the text.</returns>
    public (TextKind Kind, string Text) Next(TextHint hint)
    {
        TextKind kind = Pick(hint);
        return (kind, Create(kind, hint));
    }

    /// <summary>Creates a text of a given kind.</summary>
    /// <param name="kind">The kind.</param>
    /// <param name="hint">What the field expects.</param>
    /// <returns>The text.</returns>
    public string Create(TextKind kind, TextHint hint)
    {
        switch (kind)
        {
            case TextKind.Domain:
                _lastDomain = Domain();
                return _lastDomain;
            case TextKind.Wildcard:
                _lastDomain = "*." + Domain(withSubdomain: false);
                return _lastDomain;
            case TextKind.Duplicate:
                return _lastDomain ?? (_lastDomain = Domain());
            case TextKind.Empty:
                return string.Empty;
            case TextKind.Whitespace:
                return new string(' ', _random.Next(1, 6)) + (_random.Next(2) == 0 ? "\t" : string.Empty);
            case TextKind.Long:
                return LongText(hint);
            case TextKind.Unicode:
                return Unicode[_random.Next(Unicode.Length)];
            case TextKind.Emoji:
                return Emoji[_random.Next(Emoji.Length)];
            case TextKind.Number:
                return _random.Next(0, 120).ToString(System.Globalization.CultureInfo.InvariantCulture);
            case TextKind.OutOfRange:
                return Numbers[_random.Next(Numbers.Length)];
            case TextKind.Path:
                return Paths[_random.Next(Paths.Length)];
            case TextKind.Markup:
                return Markup[_random.Next(Markup.Length)];
            default:
                return Words[_random.Next(Words.Length)];
        }
    }

    private string Domain(bool withSubdomain = true)
    {
        string name = Names[_random.Next(Names.Length)] + (_random.Next(4) == 0 ? _random.Next(2, 99).ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty);
        string host = $"{name}.{Suffixes[_random.Next(Suffixes.Length)]}";
        return withSubdomain && _random.Next(2) == 0 ? $"{Subdomains[_random.Next(Subdomains.Length)]}.{host}" : host;
    }

    private string LongText(TextHint hint)
    {
        if (hint == TextHint.Domain)
        {
            StringBuilder labels = new();
            while (labels.Length < LongLength - 4)
            {
                _ = labels.Append(new string('a', Math.Min(60, LongLength - 4 - labels.Length))).Append('.');
            }

            return labels.ToString()[..(LongLength - 4)] + ".com";
        }

        StringBuilder text = new();
        while (text.Length < LongLength)
        {
            _ = text.Append(Words[_random.Next(Words.Length)]).Append(' ');
        }

        return text.ToString()[..LongLength];
    }

    private TextKind Pick(TextHint hint)
    {
        (TextKind Kind, int Weight)[] table = hint switch
        {
            TextHint.Domain =>
            [
                (TextKind.Domain, 40), (TextKind.Wildcard, 12), (TextKind.Duplicate, 12), (TextKind.Empty, 4), (TextKind.Whitespace, 5),
                (TextKind.Long, 5), (TextKind.Unicode, 6), (TextKind.Emoji, 3), (TextKind.Words, 6), (TextKind.Markup, 3), (TextKind.OutOfRange, 4),
            ],
            TextHint.Number =>
            [
                (TextKind.Number, 45), (TextKind.OutOfRange, 40), (TextKind.Empty, 8), (TextKind.Whitespace, 4), (TextKind.Words, 3),
            ],
            _ =>
            [
                (TextKind.Words, 30), (TextKind.Unicode, 12), (TextKind.Emoji, 6), (TextKind.Long, 8), (TextKind.Empty, 5), (TextKind.Whitespace, 6),
                (TextKind.Number, 8), (TextKind.Domain, 8), (TextKind.Markup, 6), (TextKind.Path, 4), (TextKind.OutOfRange, 5),
            ],
        };
        int roll = _random.Next(table.Sum(t => t.Weight));
        foreach ((TextKind kind, int weight) in table)
        {
            roll -= weight;
            if (roll < 0)
            {
                return kind;
            }
        }

        return table[0].Kind;
    }
}
