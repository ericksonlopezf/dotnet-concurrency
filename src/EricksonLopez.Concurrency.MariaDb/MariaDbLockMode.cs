// Copyright © Erickson Lopez. MIT License.

namespace EricksonLopez.Concurrency.MariaDb;

/// <summary>
/// Specifies MariaDB locking clauses for pessimistic record locking.
/// </summary>
public enum MariaDbLockMode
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
    /// Specifies a shared read lock (<c>LOCK IN SHARE MODE</c>).
    /// </summary>
    LockInShareMode
}
