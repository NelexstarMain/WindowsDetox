# Versioned plugin documents are an SDK type

The read/version-gate/unreadable-copy/write lifecycle of a plugin's JSON document is `Blocker.Sdk.Storage.VersionedJsonDocument<T>`,
public SDK API, instead of a copy in every plugin. Plugins compile only against the SDK, so a shared module can live nowhere
else; the price is a public API that can only grow additively. A newer format version makes the document read-only, so a
downgrade never destroys data.
