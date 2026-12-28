// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using EricksonLopez.Concurrency.Abstractions;

namespace EricksonLopez.Concurrency.Testing;

/// <summary>
/// Provides a fluent test builder for constructing <see cref="ConcurrencyConflict"/> instances with custom diagnostics and metadata.
/// </summary>
public sealed class ConcurrencyConflictBuilder
{
    private string _entityId = "test-entity-1";
    private string _entityType = "TestAggregate";
    private ConcurrencyConflictType _conflictType = ConcurrencyConflictType.VersionMismatch;
    private ConcurrencyConflictClassification _classification = ConcurrencyConflictClassification.Transient;
    private string _operation = "Update";
    private string _message = "Optimistic concurrency conflict detected during testing.";
    private ExpectedVersion? _expectedVersion = ExpectedVersion.Specific(1);
    private ActualVersion? _actualVersion = ActualVersion.From(2);
    private IConcurrencyToken? _expectedToken;
    private IConcurrencyToken? _actualToken;
    private readonly Dictionary<string, string> _metadata = [];

    /// <summary>
    /// Sets the target entity identifier for the conflict.
    /// </summary>
    /// <param name="entityId">The unique identifier of the entity.</param>
    /// <returns>This builder instance for method chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="entityId"/> is <see langword="null"/>.</exception>
    public ConcurrencyConflictBuilder WithEntityId(string entityId)
    {
        _entityId = entityId ?? throw new ArgumentNullException(nameof(entityId));
        return this;
    }

    /// <summary>
    /// Sets the target entity type name for the conflict.
    /// </summary>
    /// <param name="entityType">The type name of the entity.</param>
    /// <returns>This builder instance for method chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="entityType"/> is <see langword="null"/>.</exception>
    public ConcurrencyConflictBuilder WithEntityType(string entityType)
    {
        _entityType = entityType ?? throw new ArgumentNullException(nameof(entityType));
        return this;
    }

    /// <summary>
    /// Assigns the <see cref="ConcurrencyConflictType"/> discriminator classifying the cause of the conflict.
    /// </summary>
    /// <param name="conflictType">Conflict category (e.g., version mismatch, missing entity, or timeout).</param>
    /// <returns>This <see cref="ConcurrencyConflictBuilder"/> instance for fluent chaining.</returns>
    public ConcurrencyConflictBuilder WithConflictType(ConcurrencyConflictType conflictType)
    {
        _conflictType = conflictType;
        return this;
    }

    /// <summary>
    /// Assigns the retryability severity guiding caller recovery decisions.
    /// </summary>
    /// <param name="classification">Transient, permanent, or unknown severity classification.</param>
    /// <returns>This <see cref="ConcurrencyConflictBuilder"/> instance for fluent chaining.</returns>
    public ConcurrencyConflictBuilder WithClassification(ConcurrencyConflictClassification classification)
    {
        _classification = classification;
        return this;
    }

    /// <summary>
    /// Assigns the logical operation name active when the conflict occurred.
    /// </summary>
    /// <param name="operation">Non-null logical operation or command name.</param>
    /// <returns>This <see cref="ConcurrencyConflictBuilder"/> instance for fluent chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="operation"/> is <see langword="null"/>.</exception>
    public ConcurrencyConflictBuilder WithOperation(string operation)
    {
        _operation = operation ?? throw new ArgumentNullException(nameof(operation));
        return this;
    }

    /// <summary>
    /// Assigns the diagnostic error message surfaced in logs and <see cref="ConcurrencyException"/> payloads.
    /// </summary>
    /// <param name="message">Non-null diagnostic description of the conflict.</param>
    /// <returns>This <see cref="ConcurrencyConflictBuilder"/> instance for fluent chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="message"/> is <see langword="null"/>.</exception>
    public ConcurrencyConflictBuilder WithMessage(string message)
    {
        _message = message ?? throw new ArgumentNullException(nameof(message));
        return this;
    }

    /// <summary>
    /// Records the expected precondition version and observed store version on the conflict descriptor.
    /// </summary>
    /// <param name="expected">Version precondition asserted by the caller.</param>
    /// <param name="actual">Actual version observed during conflict detection.</param>
    /// <returns>This <see cref="ConcurrencyConflictBuilder"/> instance for fluent chaining.</returns>
    public ConcurrencyConflictBuilder WithVersions(ExpectedVersion expected, ActualVersion actual)
    {
        _expectedVersion = expected;
        _actualVersion = actual;
        return this;
    }

    /// <summary>
    /// Records the expected and observed opaque <see cref="IConcurrencyToken"/> values on the conflict descriptor.
    /// </summary>
    /// <param name="expected">Concurrency token asserted by the caller.</param>
    /// <param name="actual">Actual concurrency token observed at the store.</param>
    /// <returns>This <see cref="ConcurrencyConflictBuilder"/> instance for fluent chaining.</returns>
    public ConcurrencyConflictBuilder WithTokens(IConcurrencyToken expected, IConcurrencyToken actual)
    {
        _expectedToken = expected;
        _actualToken = actual;
        return this;
    }

    /// <summary>
    /// Inserts or overwrites a diagnostic metadata key-value pair on the conflict descriptor.
    /// </summary>
    /// <param name="key">Non-null diagnostic metadata key.</param>
    /// <param name="value">Non-null diagnostic metadata value.</param>
    /// <returns>This <see cref="ConcurrencyConflictBuilder"/> instance for fluent chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> or <paramref name="value"/> is <see langword="null"/>.</exception>
    public ConcurrencyConflictBuilder WithMetadata(string key, string value)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(value);
        _metadata[key] = value;
        return this;
    }

    /// <summary>
    /// Builds the configured <see cref="ConcurrencyConflict"/> instance.
    /// </summary>
    /// <returns>A new <see cref="ConcurrencyConflict"/> with the configured attributes.</returns>
    public ConcurrencyConflict Build()
    {
        return new ConcurrencyConflict(
            entityId: _entityId,
            entityType: _entityType,
            conflictType: _conflictType,
            classification: _classification,
            operation: _operation,
            message: _message,
            expectedVersion: _expectedVersion,
            actualVersion: _actualVersion,
            expectedToken: _expectedToken,
            actualToken: _actualToken,
            metadata: _metadata);
    }

    /// <summary>
    /// Converts a <see cref="ConcurrencyConflictBuilder"/> to a <see cref="ConcurrencyConflict"/>.
    /// </summary>
    /// <param name="builder">The builder instance to convert.</param>
    /// <returns>The built <see cref="ConcurrencyConflict"/> instance.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
    public static implicit operator ConcurrencyConflict(ConcurrencyConflictBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.Build();
    }
}
