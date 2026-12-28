# Functional Map: EricksonLopez.Concurrency (Archetype II)

This document defines the invariant-driven end-to-end functional flow of **`EricksonLopez.Concurrency`** under **Archetype II (Mediation, Cross-Cutting State, Security, Resilience & Data)**. Every component, transition contract, and Mermaid diagram maps strictly to verified symbols in [`docs/showcase/api-inventory.md`](api-inventory.md).

---

## 1. The Five Formal Invariant Axes

### Axis A: Caller Preconditions
1. **Explicit Optimistic Expectation (`ExpectedVersion` / `IConcurrencyToken`)**:
   - `default(ExpectedVersion)` evaluates to `ExpectedVersionKind.Specific` (`Version = 0`), **never** `ExpectedVersion.Any`. Callers must explicitly pass `ExpectedVersion.Specific(v)`, `ExpectedVersion.New`, `ExpectedVersion.Exists`, or `ExpectedVersion.Any`.
   - `ConcurrencyDapperExtensions.ExecuteOptimisticAsync` rejects `ExpectedVersion.Any` with `ArgumentException` to prevent accidental unconditioned writes.
2. **Non-Empty Entity Identifiers & Valid SQL Identifiers**:
   - `IConcurrencyController.VerifyVersion`, `VerifyToken`, and `ExecuteCasAsync` enforce `ArgumentException.ThrowIfNullOrWhiteSpace(entityId)`.
   - `OptimisticUpdateBuilder.BuildVersionedUpdate` enforces an ASCII allowlist (`[A-Za-z0-9_.]`) on table/column/parameter names and rejects orphan `tenantParam` when `tenantColumn` is `null`.
   - `ConcurrencyHttpExtensions.SetConcurrencyETag` rejects control characters (`< 0x20`, `0x7F`, CR/LF) and embedded `"` per RFC 9110.
3. **Non-Reentrant In-Memory CAS**:
   - Callers MUST NOT invoke `ConcurrencyController.ExecuteCasAsync` recursively/nested for the same `entityId` on the same async control flow (`AsyncLocal<ReentrancyNode?>` detects cycles and throws `InvalidOperationException`).

### Axis B: Atomicity & Consistency Boundary
1. **In-Memory CAS Boundary (`ConcurrencyController.ExecuteCasAsync`)**:
   - Per-`entityId` mutual exclusion is enforced by stripe-partitioned `RefCountedLock` (`SemaphoreSlim(1, 1)`) entries indexed via `(entityId.GetHashCode(StringComparison.Ordinal) & 0x7FFFFFFF) % StripeCount`.
   - Version check (`IConcurrencyChecker.CheckVersion`), `mutate` execution, TOCTOU guard (`entity.Version != currentVersion.Value && entity.Version != nextVersion.Value`), and monotonic `checked(Value + 1)` version progression execute atomically under the entity semaphore.
   - **No Automatic State Rollback**: If `mutate` mutates a mutable entity and subsequently throws, the caller must discard the entity or use immutable `record` `with`-expressions.
2. **Database Persistence Boundary (`ConcurrencyDapperExtensions`)**:
   - Single-statement conditional SQL (`UPDATE ... SET ..., version = version + 1 WHERE id = @Id AND version = @ExpectedVersion`) eliminates TOCTOU gaps between `SELECT` and `UPDATE`.
   - Strict single-row invariant: `rowsAffected == 1` succeeds; `rowsAffected == 0` produces `ConcurrencyConflict`; `rowsAffected < 0` or `> 1` throws `InvalidOperationException` (catching `SET NOCOUNT ON` or missing primary key predicates).
3. **Scope Demarcation (`ADR-001` / `ADR-002`)**:
   - Cross-node distributed mutual exclusion belongs to `EricksonLopez.DistributedLock`; retry backoff/circuit breaking belongs to `EricksonLopez.Resilience`.

### Axis C: Failure Model (`Result` / `CasResult` / `ConcurrencyConflict` vs Guard Exceptions)
1. **Expected Operational Failures (Non-Throwing Value/Record Contracts)**:
   - `OptimisticConcurrencyChecker.CheckVersion` / `CheckToken` / `CheckToken<TToken>` return `bool` with `[NotNullWhen(false)] out ConcurrencyConflict?`.
   - `ConcurrencyController.ExecuteCasAsync` returns `CasResult<TEntity>` (`IsSuccess` vs `IsConflict`), unless `ConcurrencyOptions.ThrowOnUnresolvedConflict` is `true` (which throws `ConcurrencyException`).
   - `ConcurrencyDapperExtensions.ExecuteOptimisticAsync` / `ExecuteOptimisticTokenAsync` return `ConcurrencyConflict?` (`null` on success).
   - `ConcurrencyResultExtensions.ToResult` / `FromRowsAffected` and `ConcurrencyErrors.FromConflict` project conflicts into `EricksonLopez.Result` (`ErrorType.Conflict`) with deterministic `ErrorRetryability` (`Transient` for `Transient`/`Retryable`/`StaleState`; `Permanent` for `NonRetryable`/`Fatal`).
2. **Programming / Configuration / Guard Exceptions**:
   - `ArgumentNullException`, `ArgumentException`, `ArgumentOutOfRangeException`: null arguments, invalid SQL identifiers, negative `ConcurrencyVersion`, CRLF in `ETag`, `ExpectedVersion.Any` in Dapper.
   - `ConcurrencyConfigurationException`: negative CAS timeouts in `ConcurrencyController` constructor.
   - `InvalidOperationException`: reentrant `ExecuteCasAsync` on the same `entityId`, `null` return from `mutate`, immutable entity failing to advance `Version`, or `rowsAffected != 0 && rowsAffected != 1`.
   - `ObjectDisposedException` / `OperationCanceledException` / `TimeoutException`: controller disposal, caller cancellation, or exceeded lock acquisition / execution timeout.

### Axis D: Temporal Semantics
1. **Lock Acquisition & Execution Timeouts**:
   - `ConcurrencyOptions.DefaultMaxAcquisitionTimeout` (default `10s`) bounds waiting on `SemaphoreSlim.WaitAsync`, throwing `TimeoutException` on contention deadlock.
   - `ConcurrencyOptions.DefaultMaxExecutionTimeout` (default `30s`) cancels a linked `CancellationTokenSource` passed to `mutate`; caller cancellation is strictly preserved as `OperationCanceledException` (`BC-014`) rather than masked as `TimeoutException`.
2. **Monotonic Version & Native Token Progression**:
   - `ConcurrencyVersion.Next()` and `ConcurrencyVersion<TEntity>.Next()` enforce `checked(Value + 1)`, throwing `OverflowException` rather than wrapping silently.
   - `XminConcurrencyToken` (`PostgreSQL xmin`), `SqlServerRowVersionToken` (`ROWVERSION`), and `OracleRowScnToken` (`ORA_ROWSCN`) delegate temporal ordering to storage-engine transaction/change counters.
3. **Bounded Retry Backoff**:
   - `RefreshAndRetryConflictResolver<TEntity>` bounds reload attempts via `MaxRetries` (`>= 1`) and optional `RetryDelayProvider(attempt)` backoff delays.

### Axis E: Safety & Liveness Guarantees Under Concurrency or Partial Partitions
1. **Safety**:
   - Under concurrent in-memory `ExecuteCasAsync` calls for the same `entityId`, at most one caller holds the entity semaphore and succeeds for a given `ExpectedVersion`; all competing callers observing stale versions fail deterministically with `VersionMismatch`.
   - Under database writes, ACID row locks guarantee at most one `UPDATE ... WHERE version = @ExpectedVersion` returns `rowsAffected == 1`.
   - Under `ConcurrencyController.Dispose()`, `_disposeCts` cancels waiting/pre-mutation callers immediately while deferring `RefCountedLock` disposal until the final active reference holder exits (`_disposeCtsRefCount`).
   - Idle `RefCountedLock` retention is capped at `ConcurrencyOptions.MaxPooledLocks` (default `4096`) to eliminate unbounded memory growth after cardinality bursts.
2. **Liveness**:
   - Striped partitioning (`Math.Max(256, ProcessorCount * 8)`) prevents unrelated entities from blocking on lock map lookups.
   - Dialect classifiers (`PostgreSqlConcurrencyErrorClassifier`, `SqlServerErrorClassifier`, `MySqlConcurrencyErrorClassifier`, `MariaDbConcurrencyErrorClassifier`, `OracleConcurrencyErrorClassifier`, `SqliteConcurrencyErrorClassifier`) distinguish `Transient` failures (`40001`, `40P01`, `1205`, `1213`, `ORA-00060`, `SQLITE_BUSY`) from `NonRetryable` / `StaleState` collisions so outer policies can recover without infinite retry storms.

---

## 2. Archetype II End-to-End Stage Transitions

| Stage | Input Type | Responsible Component | Observable Mutation / Effect | Output Type |
|---|---|---|---|---|
| **1. Application Entry & Context / Tenant Resolution** | `HttpRequest` / `IComcurrencyAwareRequest<TResponse>` / `TEntity` | `ConcurrencyHttpExtensions`, `OptimisticUpdateBuilder` | Extracts `If-Match` / `If-None-Match` (`*` -> `Exists`/`New`, ETag -> `Specific`/`ConcurrencyToken`) and binds authenticated `tenant_id` | `ExpectedVersion?`, `ConcurrencyToken?`, parameterized SQL `string` |
| **2. Pipeline Interception & Precondition Guard** | `TRequest`, `HttpContext`, `ExpectedVersion` | `ConcurrencyBehavior<TRequest, TResponse>`, `ConcurrencyConflictMiddleware`, `OptimisticConcurrencyChecker` | Starts OpenTelemetry `Activity`, validates `entityId`, performs 0-byte struct comparison (`CheckVersion` / `CheckToken<TToken>`) | `bool` + `out ConcurrencyConflict?` or `TResponse` |
| **3. Resource Acquisition (CAS Lock / Conditional SQL)** | `TEntity`, `ExpectedVersion`, `entityId` | `ConcurrencyController`, `ConcurrencyDapperExtensions` | Acquires striped `RefCountedLock` (`AsyncLocal` reentrancy check + acquisition timeout) or executes single-statement conditional `UPDATE` | `SemaphoreSlim` lease or SQL `rowsAffected` (`int`) |
| **4. Core Execution & Storage Persistence** | `mutate` delegate / `IDbConnection` + `CommandDefinition` | `ConcurrencyController.ExecuteCasAsync`, `UInt32BigIntTypeHandler`, `RowVersionTypeHandler` | Mutates aggregate under execution timeout, advances `IMutableVersionedEntity.Version` (`checked(Value + 1)`), or commits DB row with `DbType.Int64` binding | `CasResult<TEntity>` or `ConcurrencyConflict?` |
| **5. Telemetry, Classification & Result Wrapping** | `CasResult<TEntity>`, `ConcurrencyConflict?`, `DbException` | `ConcurrencyDiagnostics`, Dialect `*ErrorClassifier`, `ConcurrencyErrors`, `ConcurrencyResultExtensions` | Emits `ActivitySource` tags + `Meter` counters/histograms, classifies native DB codes, maps conflicts to `EricksonLopez.Result` (`ErrorType.Conflict`) | `Result`, `Result<TEntity>`, `Error` |
| **6. Deterministic Release, Reconciliation & Response** | `ConcurrencyConflict`, `HttpContext`, `RefCountedLock` | `IConcurrencyConflictResolver<TEntity>`, `ConcurrencyConflictHttpResult`, `ConcurrencyController.ReleaseLock` | Runs `Reject`/`LastWriteWins`/`Delegate`/`RefreshAndRetry` resolver, returns pooled lock (bounded by `MaxPooledLocks`), writes RFC 7807 HTTP 409 JSON + `ETag` via `ConcurrencyProblemDetailsJsonContext` | `ConflictResolution<TEntity>`, HTTP 409 `application/problem+json` |

---

## 3. Mermaid 12 End-to-End Functional Flow

```mermaid
flowchart LR
    S1["1. Entry: HttpRequest / IConcurrencyAwareRequest"] --> S2["2. Guard: OptimisticConcurrencyChecker / ConcurrencyBehavior"]
    S2 --> S3["3. Acquire: ConcurrencyController / ExecuteOptimisticAsync"]
    S3 --> S4["4. Execute: CAS Mutate or Conditional SQL UPDATE"]
    S4 --> S5["5. Telemetry: ConcurrencyDiagnostics and Error Classifiers"]
    S5 --> S6["6. Release: Resolver / Result&lt;TEntity&gt; / HTTP 409 ETag"]
```

```mermaid
stateDiagram-v2
    [*] --> Ready : "Entity Version = N"
    Ready --> LockAcquired : "ExecuteCasAsync(ExpectedVersion)"
    LockAcquired --> RejectedReentrant : "AsyncLocal ReentrancyNode match"
    RejectedReentrant --> [*] : "Throw InvalidOperationException"
    LockAcquired --> Mutating : "ExpectedVersion.Matches(N) == true"
    LockAcquired --> Conflicted : "ExpectedVersion.Matches(N) == false"
    Mutating --> Succeeded : "checked(N + 1) assigned"
    Conflicted --> Resolving : "IConcurrencyConflictResolver.ResolveAsync()"
    Resolving --> Succeeded : "Merged / LWW / RefreshAndRetry"
    Resolving --> FailedResult : "Reject -> Result.Failure(Error)"
    Succeeded --> [*] : "RefCountedLock pooled or disposed"
    FailedResult --> [*] : "HTTP 409 ConcurrencyProblemDetails"
```
