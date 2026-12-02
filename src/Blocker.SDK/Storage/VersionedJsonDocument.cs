using System.Globalization;
using System.Text.Json;

namespace Blocker.Sdk.Storage;

/// <summary>Describes one JSON document held in <see cref="IPluginStorage"/> for <see cref="VersionedJsonDocument{T}"/>.</summary>
/// <typeparam name="T">The document type.</typeparam>
public sealed class VersionedJsonDocumentOptions<T>
    where T : class
{
    /// <summary>Gets the storage key of the document.</summary>
    public required string Key { get; init; }

    /// <summary>Gets the storage key under which a copy of an unreadable document is kept.</summary>
    public required string UnreadableKey { get; init; }

    /// <summary>Gets the format version this code writes. Documents with a higher version are read-only.</summary>
    public required int CurrentVersion { get; init; }

    /// <summary>Gets the function that reads the format version out of a loaded document.</summary>
    public required Func<T, int> VersionOf { get; init; }

    /// <summary>Gets the serializer options used for reading and writing.</summary>
    public required JsonSerializerOptions Json { get; init; }

    /// <summary>
    /// Gets the name of the top-level JSON property that holds the format version, or <see langword="null"/> to ignore it.
    /// When set, a document that cannot be deserialized but declares a newer version is treated as read-only instead of unreadable.
    /// </summary>
    public string? VersionProperty { get; init; }

    /// <summary>
    /// Gets a function that turns the raw text of an unreadable document into the text that is kept under
    /// <see cref="UnreadableKey"/>, or <see langword="null"/> to keep the first unreadable text only, cut to
    /// <see cref="MaxUnreadableChars"/>. When set, every unreadable document replaces the earlier copy and the function owns any size limit.
    /// </summary>
    public Func<string, string>? FormatUnreadableCopy { get; init; }

    /// <summary>Gets the maximum number of characters kept when <see cref="FormatUnreadableCopy"/> is not set.</summary>
    public int MaxUnreadableChars { get; init; } = 64 * 1024;
}

/// <summary>The result of <see cref="VersionedJsonDocument{T}.LoadAsync"/>.</summary>
/// <typeparam name="T">The document type.</typeparam>
/// <param name="Value">The document, or <see langword="null"/> when it is missing, unreadable or could not be parsed because it is newer.</param>
/// <param name="ReadOnly">Whether the stored document has a newer format version and must never be overwritten.</param>
/// <param name="Unreadable">Whether the stored text could not be read and a copy was kept under the unreadable key.</param>
/// <param name="Problem">A description of what was wrong with the stored document, or <see langword="null"/> when nothing was.</param>
/// <param name="KeepFailure">Why the copy of an unreadable document could not be kept, or <see langword="null"/>.</param>
public readonly record struct VersionedJsonLoad<T>(T? Value, bool ReadOnly, bool Unreadable, string? Problem, string? KeepFailure)
    where T : class;

/// <summary>
/// The lifecycle of one versioned JSON document in <see cref="IPluginStorage"/>: read and deserialize it, never overwrite a document
/// written by a newer format version, keep a copy of an unreadable document and start empty, and serialize and write it back.
/// </summary>
/// <remarks>Storage failures other than a failed copy of an unreadable document surface as <see cref="PluginStorageException"/>.</remarks>
/// <typeparam name="T">The document type.</typeparam>
public sealed class VersionedJsonDocument<T>
    where T : class
{
    private readonly IPluginStorage _storage;
    private readonly VersionedJsonDocumentOptions<T> _options;
    private volatile bool _readOnly;

    /// <summary>Creates the document handle.</summary>
    /// <param name="storage">The plugin storage.</param>
    /// <param name="options">Where and how the document is stored.</param>
    public VersionedJsonDocument(IPluginStorage storage, VersionedJsonDocumentOptions<T> options)
    {
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(options);
        _storage = storage;
        _options = options;
    }

    /// <summary>Gets whether the last load found a newer format version, after which <see cref="WriteAsync"/> never writes.</summary>
    public bool ReadOnly => _readOnly;

    /// <summary>Reads the document. A missing document yields no value; an unreadable one yields no value after a copy was kept.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The document and what was found.</returns>
    /// <exception cref="PluginStorageException">The storage could not be read.</exception>
    public async ValueTask<VersionedJsonLoad<T>> LoadAsync(CancellationToken cancellationToken)
    {
        string? json = await _storage.ReadAsync(_options.Key, cancellationToken).ConfigureAwait(false);
        if (json is null)
        {
            _readOnly = false;
            return new VersionedJsonLoad<T>(null, false, false, null, null);
        }

        T value;
        try
        {
            value = JsonSerializer.Deserialize<T>(json, _options.Json) ?? throw new JsonException("The document is empty.");
        }
        catch (JsonException ex)
        {
            if (_options.VersionProperty is not null && PeekVersion(json, _options.VersionProperty) is var declared && declared > _options.CurrentVersion)
            {
                _readOnly = true;
                return new VersionedJsonLoad<T>(null, true, false, NewerProblem(declared), null);
            }

            _readOnly = false;
            string? keepFailure = await KeepUnreadableCopyAsync(json, cancellationToken).ConfigureAwait(false);
            return new VersionedJsonLoad<T>(null, false, true, ex.Message, keepFailure);
        }

        int version = _options.VersionOf(value);
        _readOnly = version > _options.CurrentVersion;
        return new VersionedJsonLoad<T>(value, _readOnly, false, _readOnly ? NewerProblem(version) : null, null);
    }

    /// <summary>Serializes a document with the configured options.</summary>
    /// <param name="value">The document.</param>
    /// <returns>The JSON text to hand to <see cref="WriteAsync"/>.</returns>
    public string Serialize(T value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return JsonSerializer.Serialize(value, _options.Json);
    }

    /// <summary>Writes serialized text unless the stored document is read-only.</summary>
    /// <param name="json">Text produced by <see cref="Serialize"/>.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns><see langword="true"/> when the text was written, <see langword="false"/> when the document is read-only.</returns>
    /// <exception cref="PluginStorageException">The quota would be exceeded or the storage could not be written.</exception>
    public async ValueTask<bool> WriteAsync(string json, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (_readOnly)
        {
            return false;
        }

        await _storage.WriteAsync(_options.Key, json, cancellationToken).ConfigureAwait(false);
        return true;
    }

    private static int PeekVersion(string json, string property)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty(property, out JsonElement version)
                && version.TryGetInt32(out int number)
                    ? number
                    : 0;
        }
        catch (JsonException)
        {
            return 0;
        }
    }

    private string NewerProblem(int version) =>
        string.Create(CultureInfo.InvariantCulture, $"Format version {version} is newer than {_options.CurrentVersion}.");

    private async ValueTask<string?> KeepUnreadableCopyAsync(string raw, CancellationToken cancellationToken)
    {
        try
        {
            if (_options.FormatUnreadableCopy is { } format)
            {
                await _storage.WriteAsync(_options.UnreadableKey, format(raw), cancellationToken).ConfigureAwait(false);
            }
            else if (await _storage.ReadAsync(_options.UnreadableKey, cancellationToken).ConfigureAwait(false) is null)
            {
                string kept = raw.Length > _options.MaxUnreadableChars ? raw[.._options.MaxUnreadableChars] : raw;
                await _storage.WriteAsync(_options.UnreadableKey, kept, cancellationToken).ConfigureAwait(false);
            }

            return null;
        }
        catch (IOException ex)
        {
            return ex.Message;
        }
    }
}
