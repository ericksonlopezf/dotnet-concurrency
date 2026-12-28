// Copyright © Erickson Lopez. MIT License.

namespace EricksonLopez.Concurrency.MySql;

/// <summary>
/// Specifies MySQL locking clauses for pessimistic record locking.
/// </summary>
public enum MySqlLockMode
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
    ForUpdateSkipLocked,

    /// <summary>
    /// Specifies a shared read lock (<c>FOR SHARE</c>).
    /// </summary>
    ForShare
}
