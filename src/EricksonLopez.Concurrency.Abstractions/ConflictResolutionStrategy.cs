// Copyright © Erickson Lopez. MIT License.

namespace EricksonLopez.Concurrency.Abstractions;

/// <summary>
/// Defines the strategy used to resolve a detected optimistic concurrency conflict.
/// </summary>
public enum ConflictResolutionStrategy : byte
{
    /// <summary>Specifies rejecting the update and returning a conflict failure to the caller (default).</summary>
    Reject = 0,
    /// <summary>Specifies explicitly overwriting storage with the latest in-memory state (Last-Write-Wins; not recommended by default).</summary>
    LastWriteWinsExplicit = 1,
    /// <summary>Specifies executing a domain-specific merge reconciling both states without losing business invariant consistency.</summary>
    MergeDomainSpecific = 2,
    /// <summary>Specifies reloading the latest state from storage, re-applying the domain mutation, and retrying.</summary>
    RefreshAndRetry = 3
}
