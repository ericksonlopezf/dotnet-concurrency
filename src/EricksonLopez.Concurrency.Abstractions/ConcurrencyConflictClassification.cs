// Copyright © Erickson Lopez. MIT License.

namespace EricksonLopez.Concurrency.Abstractions;

/// <summary>
/// Specifies the operational classification of a concurrency conflict to guide higher-level resilience, retry, and resolution decisions.
/// </summary>
public enum ConcurrencyConflictClassification : byte
{
    /// <summary>Specifies a transient database conflict (e.g., deadlock or serialization failure) that may succeed upon immediate transaction retry.</summary>
    Transient = 0,
    /// <summary>Specifies a conflict that is safe to retry by reloading state and reapplying domain invariants.</summary>
    Retryable = 1,
    /// <summary>Specifies a non-retryable state conflict that requires client interaction or manual resolution.</summary>
    NonRetryable = 2,
    /// <summary>Specifies stale client state where the resource has progressed beyond the caller's snapshot.</summary>
    StaleState = 3,
    /// <summary>Specifies a fatal or corrupted concurrency condition.</summary>
    Fatal = 4
}
