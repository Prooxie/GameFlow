using GameFlow.Core.Models;

namespace GameFlow.Infrastructure.Runtime;

/// <summary>Outcome of the last completed write on the serial runtime loop.</summary>
public enum OutputWriteStatus { Accepted, Unavailable, Failed }

/// <summary>
/// Contract for any sink the runtime can write virtual controller snapshots to.
/// </summary>
public interface IOutputSink : IAsyncDisposable
{
    /// <summary>Human-readable name (used in diagnostics and the dashboard).</summary>
    string DisplayName { get; }

    /// <summary>Sinks that handle failures internally must report the outcome here.</summary>
    OutputWriteStatus LastWriteStatus => OutputWriteStatus.Accepted;

    /// <summary>
    /// (Vendor id, Product id) of the virtual device this sink advertises to the
    /// host OS, when applicable. Returned non-null by sinks that emit a real
    /// virtual device through a kernel driver: the runtime then
    /// asks the input device catalog to hide any input device matching the same
    /// signature, so the user does not see the runtime's own output device in
    /// the input source dropdown.
    ///
    /// Native gamepads return null because discovery excludes their explicit product marker.
    /// Returns null for sinks that don't materialise as an OS-visible device
    /// (mock/no-op sinks, log-only sinks, etc.) — those don't need filtering.
    /// </summary>
    (ushort Vid, ushort Pid)? OwnedHardwareSignature => null;

    /// <summary>
    /// When the sink's virtual device was actually CREATED, or null when
    /// no device currently exists. The catalog uses this to hide only
    /// devices that APPEARED after this moment — so a real pad of the
    /// same model that was already connected stays visible, while the
    /// sink's own emitted device (which by definition enumerates after
    /// creation) is filtered from the app's input list.
    /// </summary>
    DateTimeOffset? OwnedSignatureActivatedAt => null;

    /// <summary>
    /// Pushes a virtual controller snapshot to the underlying device.
    /// Implementations should be cheap to call at the runtime tick rate.
    /// </summary>
    /// <param name="snapshot">The virtual controller state to write.</param>
    /// <param name="cancellationToken">Cancellation token for the runtime tick.</param>
    /// <returns>A task that completes when the snapshot has been queued.</returns>
    ValueTask WriteAsync(ControllerSnapshot snapshot, CancellationToken cancellationToken);
}
