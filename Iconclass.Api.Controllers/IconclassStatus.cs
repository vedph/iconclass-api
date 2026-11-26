using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Iconclass.Api.Controllers;

/// <summary>
/// The state of the Iconclass data service.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<IconclassState>))]
public enum IconclassState
{
    /// <summary>
    /// Initialization has not completed yet.
    /// </summary>
    Initializing = 0,

    /// <summary>
    /// The database is being seeded from the data files.
    /// </summary>
    Seeding,

    /// <summary>
    /// The data are ready.
    /// </summary>
    Ready,

    /// <summary>
    /// No database is available, and no data files were found to seed it.
    /// </summary>
    Unavailable,

    /// <summary>
    /// Initialization failed.
    /// </summary>
    Failed
}

/// <summary>
/// The status of the Iconclass data service, shared between the
/// initialization service and the controllers (singleton).
/// </summary>
public sealed class IconclassStatus
{
    private readonly object _lock = new();
    private IconclassState _state;
    private string? _message;
    private IReadOnlyDictionary<string, string>? _metadata;

    /// <summary>
    /// The current state.
    /// </summary>
    public IconclassState State
    {
        get { lock (_lock) return _state; }
    }

    /// <summary>
    /// A message describing the state.
    /// </summary>
    public string? Message
    {
        get { lock (_lock) return _message; }
    }

    /// <summary>
    /// The metadata of the imported data, when ready.
    /// </summary>
    public IReadOnlyDictionary<string, string>? Metadata
    {
        get { lock (_lock) return _metadata; }
    }

    /// <summary>
    /// The time of the last state change (UTC).
    /// </summary>
    public DateTime Since { get; private set; } = DateTime.UtcNow;

    /// <summary>
    /// True if the data are ready.
    /// </summary>
    public bool IsReady => State == IconclassState.Ready;

    /// <summary>
    /// Sets the state.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <param name="message">The optional message.</param>
    /// <param name="metadata">The optional metadata.</param>
    public void Set(IconclassState state, string? message = null,
        IReadOnlyDictionary<string, string>? metadata = null)
    {
        lock (_lock)
        {
            _state = state;
            _message = message;
            if (metadata != null) _metadata = metadata;
            Since = DateTime.UtcNow;
        }
    }
}
