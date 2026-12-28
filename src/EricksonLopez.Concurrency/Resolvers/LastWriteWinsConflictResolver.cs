// Copyright © Erickson Lopez. MIT License.
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.Diagnostics;

namespace EricksonLopez.Concurrency.Resolvers;

/// <summary>
/// Resolves optimistic concurrency conflicts by explicitly overwriting storage with the local proposed state.
/// </summary>
/// <remarks>
/// Use this resolver with caution as it unconditionally overwrites concurrent modifications without domain inspection.
/// </remarks>
/// <typeparam name="TEntity">The type of the domain entity or aggregate root.</typeparam>
public sealed class LastWriteWinsConflictResolver<TEntity> : IConcurrencyConflictResolver<TEntity>
    where TEntity : class
{
    private readonly bool _synchronizeVersionFromActual;
    private readonly bool _rejectNonRetryable;

    /// <summary>
    /// Gets the shared singleton instance of <see cref="LastWriteWinsConflictResolver{TEntity}"/>.
    /// </summary>
    public static readonly LastWriteWinsConflictResolver<TEntity> Instance = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="LastWriteWinsConflictResolver{TEntity}"/> class with default unconditional overwrite semantics.
    /// </summary>
    public LastWriteWinsConflictResolver()
        : this(synchronizeVersionFromActual: false, rejectNonRetryable: false)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="LastWriteWinsConflictResolver{TEntity}"/> class with configurable version synchronization and classification filtering.
    /// </summary>
    /// <param name="synchronizeVersionFromActual">When <see langword="true"/> and the proposed entity implements <see cref="IMutableVersionedEntity"/>, synchronizes the proposed entity version to the actual storage version so subsequent conditional updates match.</param>
    /// <param name="rejectNonRetryable">When <see langword="true"/>, rejects conflicts classified as <see cref="ConcurrencyConflictClassification.NonRetryable"/> or <see cref="ConcurrencyConflictClassification.Fatal"/>.</param>
    public LastWriteWinsConflictResolver(bool synchronizeVersionFromActual, bool rejectNonRetryable = true)
    {
        _synchronizeVersionFromActual = synchronizeVersionFromActual;
        _rejectNonRetryable = rejectNonRetryable;
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException"><paramref name="proposedEntity"/> is <see langword="null"/>.</exception>
    public ValueTask<ConflictResolution<TEntity>> ResolveAsync(
        TEntity proposedEntity,
        TEntity? currentDatabaseEntity,
        ConcurrencyConflict conflict,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(proposedEntity);

        if (_rejectNonRetryable && conflict is not null &&
            conflict.Classification is ConcurrencyConflictClassification.NonRetryable or ConcurrencyConflictClassification.Fatal)
        {
            return ValueTask.FromResult(ConflictResolution.Rejected<TEntity>($"Cannot apply Last-Write-Wins to conflict classified as {conflict.Classification}."));
        }

        if (_synchronizeVersionFromActual && proposedEntity is IMutableVersionedEntity mutable)
        {
            if (currentDatabaseEntity is IVersionedEntity dbVersioned)
            {
                mutable.Version = dbVersioned.Version;
            }
            else if (conflict?.ActualVersion is { Exists: true } actualVersion)
            {
                mutable.Version = actualVersion.Version.Value;
            }
        }

        ConcurrencyDiagnostics.RecordMerge(
            Activity.Current,
            typeof(TEntity).Name,
            nameof(ConflictResolutionStrategy.LastWriteWinsExplicit));

        return ValueTask.FromResult(ConflictResolution.LastWriteWins(proposedEntity, "Explicit Last-Write-Wins overwrite strategy applied."));
    }
}
