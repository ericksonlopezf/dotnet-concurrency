// Copyright © Erickson Lopez. MIT License.
using System;
using EricksonLopez.Concurrency.Abstractions;

namespace EricksonLopez.Concurrency.DependencyInjection;

/// <summary>
/// Specifies configuration options and default behaviors for the concurrency framework.
/// </summary>
public sealed class ConcurrencyOptions
{
    /// <summary>
    /// Gets or sets the default strategy applied when a concurrency conflict is detected.
    /// </summary>
    /// <remarks>
    /// The default value is <see cref="ConflictResolutionStrategy.Reject"/>.
    /// </remarks>
    public ConflictResolutionStrategy DefaultResolutionStrategy { get; set; } = ConflictResolutionStrategy.Reject;

    /// <summary>
    /// Gets or sets a value indicating whether OpenTelemetry activity tracking and metrics are enabled.
    /// </summary>
    /// <remarks>
    /// The default value is <see langword="true"/>.
    /// </remarks>
    public bool EnableDiagnostics { get; set; } = true;

    /// <summary>
    /// Gets or sets the default conflict classification assigned when generating generic version mismatch conflicts.
    /// </summary>
    /// <remarks>
    /// The default value is <see cref="ConcurrencyConflictClassification.Transient"/>.
    /// </remarks>
    public ConcurrencyConflictClassification DefaultConflictClassification { get; set; } = ConcurrencyConflictClassification.Transient;

    /// <summary>
    /// Gets or sets a value indicating whether detailed contextual tags are attached to OpenTelemetry activities.
    /// </summary>
    /// <remarks>
    /// The default value is <see langword="true"/>.
    /// </remarks>
    public bool RecordDetailedActivityTags { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether unresolved conflicts throw a <see cref="ConcurrencyException"/> automatically.
    /// </summary>
    /// <remarks>
    /// The default value is <see langword="false"/> (returns conflict model for caller inspection).
    /// </remarks>
    public bool ThrowOnUnresolvedConflict { get; set; }

    /// <summary>
    /// Gets or sets the default maximum time to wait when acquiring an optimistic in-memory lock.
    /// </summary>
    /// <remarks>
    /// The default value is 10 seconds (<see cref="TimeSpan.FromSeconds(double)"/> with <c>10</c>). Must be non-negative or equal to <see cref="System.Threading.Timeout.InfiniteTimeSpan"/>; otherwise, <see cref="Controllers.ConcurrencyController"/> throws <see cref="ConcurrencyConfigurationException"/>.
    /// If a lock cannot be acquired within this time, a <see cref="TimeoutException"/> is thrown to prevent deadlocks.
    /// </remarks>
    public TimeSpan DefaultMaxAcquisitionTimeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Gets or sets the default maximum time a mutation delegate is allowed to execute while holding the in-memory lock.
    /// </summary>
    /// <remarks>
    /// The default value is 30 seconds (<see cref="TimeSpan.FromSeconds(double)"/> with <c>30</c>). Must be non-negative or equal to <see cref="System.Threading.Timeout.InfiniteTimeSpan"/>; otherwise, <see cref="Controllers.ConcurrencyController"/> throws <see cref="ConcurrencyConfigurationException"/>.
    /// If the delegate execution exceeds this time, the provided cancellation token is cancelled and a <see cref="TimeoutException"/> is thrown.
    /// </remarks>
    public TimeSpan DefaultMaxExecutionTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Calculates the default stripe count based on the specified processor count.
    /// </summary>
    /// <param name="processorCount">The number of available processors.</param>
    /// <returns>The calculated stripe count, with a minimum of 256.</returns>
    public static int CalculateDefaultStripeCount(int processorCount) =>
        Math.Max(256, processorCount * 8);

    /// <summary>
    /// Gets or sets the number of stripes (partitions) used by the concurrency controller to shard internal locks.
    /// </summary>
    /// <remarks>
    /// The default value is calculated as <see cref="Environment.ProcessorCount"/> * 8, with a minimum of <c>256</c> stripes.
    /// Values less than <c>1</c> are clamped to <c>1</c>. Higher values reduce false-sharing contention at the cost of slight memory overhead.
    /// </remarks>
    public int StripeCount { get; set; } = CalculateDefaultStripeCount(Environment.ProcessorCount);

    /// <summary>
    /// Gets or sets the maximum number of idle per-entity <c>SemaphoreSlim</c> instances retained in the internal lock pool after high-cardinality bursts.
    /// </summary>
    /// <remarks>
    /// The default value is <c>4096</c> pooled lock instances. Negative values are clamped to <c>0</c>, disabling pooling.
    /// Surplus lock instances above this capacity are disposed immediately upon release to prevent unbounded memory retention.
    /// </remarks>
    public int MaxPooledLocks { get; set; } = 4096;
}
