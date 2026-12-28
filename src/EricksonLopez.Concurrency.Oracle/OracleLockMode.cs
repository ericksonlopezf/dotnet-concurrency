// Copyright © Erickson Lopez. MIT License.

namespace EricksonLopez.Concurrency.Oracle;

/// <summary>
/// Specifies Oracle locking clauses for pessimistic record locking.
/// </summary>
public enum OracleLockMode
{
    /// <summary>
    /// Specifies an exclusive write lock (<c>FOR UPDATE</c>).
    /// </summary>
    ForUpdate,

    /// <summary>
    /// Specifies an exclusive write lock that fails immediately if locked (<c>FOR UPDATE NOWAIT</c>).
    /// </summary>
    ForUpdateNowait,

    /// <summary>
    /// Specifies an exclusive write lock that skips locked records (<c>FOR UPDATE SKIP LOCKED</c>).
    /// </summary>
    ForUpdateSkipLocked
}
