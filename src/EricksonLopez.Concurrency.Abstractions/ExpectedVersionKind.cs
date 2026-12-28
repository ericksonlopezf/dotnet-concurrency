// Copyright © Erickson Lopez. MIT License.

namespace EricksonLopez.Concurrency.Abstractions;

/// <summary>
/// Specifies the expected version semantics for an optimistic concurrency operation.
/// </summary>
public enum ExpectedVersionKind : byte
{
    /// <summary>Specifies matching an exact numeric version. Because this is the default value (<c>0</c>), <c>default(ExpectedVersion)</c> expects version <c>0</c> rather than any version.</summary>
    Specific = 0,
    /// <summary>Specifies matching any version, disabling the optimistic version mismatch check.</summary>
    Any = 1,
    /// <summary>Specifies expecting that the target entity does not yet exist (version <c>0</c> / <see cref="ConcurrencyVersion.None"/>).</summary>
    New = 2,
    /// <summary>Specifies expecting that the target entity exists with any non-zero version.</summary>
    Exists = 3
}
