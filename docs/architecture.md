# EricksonLopez.Concurrency — Architectural Standards & Design Rules

## 1. Clean Architecture & Layer Responsibilities

`EricksonLopez.Concurrency` strictly adheres to Clean Architecture layer isolation:

```
[ Domain / Abstractions ]
           ▲
           │
[ Application / Core & Result & Mediator ]
           ▲
           │
[ Infrastructure / Dapper, AspNetCore & Database Dialects ]
```

### Layer Permitted Matrix

| Layer | Permitted Types & Constructs | Strictly Prohibited |
|---|---|---|
| **Abstractions** | `IVersionedEntity`, `IConcurrencyToken`, `ConcurrencyVersion`, `ConcurrencyToken`, `ExpectedVersion`, `ActualVersion`, `ConcurrencyConflict`, `IConcurrencyChecker`, `IConcurrencyController`, Exceptions | References to Dapper, Npgsql, SQLite, HTTP headers, serialization attributes, reflection |
| **Core** | `OptimisticConcurrencyChecker`, `ConcurrencyController`, conflict resolvers (`Reject`, `LastWriteWins`, `Delegate`, `RefreshAndRetry`), `ConcurrencyDiagnostics`, options, DI extensions | Database drivers, SQL queries, ASP.NET Core controllers |
| **Result Adapter** | `ConcurrencyErrors`, `ConcurrencyResultExtensions`, mapping to `ErrorType.Conflict` | Database persistence, Dapper queries |
| **Dapper Adapter** | `ExecuteOptimisticAsync`, `ExecuteOptimisticTokenAsync`, `OptimisticUpdateBuilder`, `UInt32BigIntTypeHandler` | Direct domain invariant modifications, database-specific driver types |
| **PostgreSQL Adapter** | `PostgreSqlConcurrencyErrorClassifier`, `XminConcurrencyToken`, `RowVersionTypeHandler`, `PostgreSqlLockExtensions` | Dapper dependency, Entity Framework references, cross-dialect drivers |
| **SQL Server Adapter** | `SqlServerErrorClassifier`, `SqlServerRowVersionToken`, `SqlServerLockExtensions` | Dapper dependency, PostgreSQL types, cross-dialect drivers |
| **MySQL & MariaDB Adapters** | `MySqlConcurrencyErrorClassifier`, `MariaDbConcurrencyErrorClassifier`, locking extensions | Cross-dialect driver dependencies |
| **Oracle Adapter** | `OracleConcurrencyErrorClassifier`, `OracleRowScnToken`, locking extensions | Cross-dialect driver dependencies |
| **SQLite Adapter** | `SqliteConcurrencyErrorClassifier` | Server database driver dependencies |
| **Mediator Adapter** | `IConcurrencyAwareRequest`, `ConcurrencyBehavior`, OpenTelemetry activity tracing | Direct database access, business rules |
| **AspNetCore Adapter** | `ConcurrencyConflictMiddleware`, `ConcurrencyConflictHttpResult`, `ConcurrencyProblemDetails`, `ConcurrencyProblemDetailsJsonContext`, `ConcurrencyHttpExtensions` | Direct DB access, business rules |
| **Testing Adapter** | `FakeConcurrencyController`, `ConcurrencyConflictBuilder`, invocation audit records | Reflection mocking frameworks |

---

## 2. AST-Grounded Mermaid Architecture Suite

### 2.1. Package Topology & Dependency Direction

```mermaid
flowchart TD
    Abs["EricksonLopez.Concurrency.Abstractions"]
    Core["EricksonLopez.Concurrency"]
    Dapper["EricksonLopez.Concurrency.Dapper"]
    Result["EricksonLopez.Concurrency.Result"]
    Mediator["EricksonLopez.Concurrency.Mediator"]
    AspNetCore["EricksonLopez.Concurrency.AspNetCore"]
    Testing["EricksonLopez.Concurrency.Testing"]
    PG["EricksonLopez.Concurrency.PostgreSql"]
    SqlSrv["EricksonLopez.Concurrency.SqlServer"]
    MySql["EricksonLopez.Concurrency.MySql"]
    MariaDb["EricksonLopez.Concurrency.MariaDb"]
    Oracle["EricksonLopez.Concurrency.Oracle"]
    Sqlite["EricksonLopez.Concurrency.Sqlite"]

    Core --> Abs
    Dapper --> Abs
    Dapper --> Core
    Mediator --> Abs
    Mediator --> Core
    Result --> Abs
    AspNetCore --> Abs
    Testing --> Abs
    PG --> Abs
    SqlSrv --> Abs
    MySql --> Abs
    MariaDb --> Abs
    Oracle --> Abs
    Sqlite --> Abs
```

### 2.2. End-to-End Archetype II Execution Flow

```mermaid
flowchart LR
    Entry["1. Entry: HttpRequest or IConcurrencyAwareRequest"] --> Guard["2. Guard: OptimisticConcurrencyChecker"]
    Guard --> Acquire["3. Acquire: ConcurrencyController or ExecuteOptimisticAsync"]
    Acquire --> Execute["4. Execute: CAS Mutate or Conditional SQL UPDATE"]
    Execute --> Classify["5. Classify: ConcurrencyDiagnostics and Error Classifiers"]
    Classify --> Release["6. Release: IConcurrencyConflictResolver or Result or HTTP 409"]
```

### 2.3. Runtime Sequence: In-Memory CAS & Dapper Persistence

```mermaid
sequenceDiagram
    autonumber
    actor Caller as "Application Handler"
    participant Controller as "ConcurrencyController"
    participant Checker as "OptimisticConcurrencyChecker"
    participant Dapper as "ConcurrencyDapperExtensions"
    participant DB as "Relational Database"

    Caller->>Controller: "ExecuteCasAsync(entity, ExpectedVersion, entityId, mutate)"
    Controller->>Checker: "CheckVersion(expected, actual, entityId, entityType)"
    alt "Version Matches"
        Checker-->>Controller: "true"
        Controller-->>Caller: "CasResult.Succeeded(mutated, nextVersion)"
        Caller->>Dapper: "ExecuteOptimisticAsync(sql, param, expected, entityId, entityType)"
        Dapper->>DB: "UPDATE ... SET version = version + 1 WHERE id = @Id AND version = @ExpectedVersion"
        DB-->>Dapper: "rowsAffected = 1"
        Dapper-->>Caller: "null (No Conflict)"
    else "Version Mismatch"
        Checker-->>Controller: "false (ConcurrencyConflict)"
        Controller-->>Caller: "CasResult.Conflicted(conflict)"
    end
```

### 2.4. State Lifecycle: Versioned Entity & CAS Lock

```mermaid
stateDiagram-v2
    [*] --> NewEntity : "Version = 0 (ExpectedVersion.New)"
    NewEntity --> ActiveEntity : "Insert succeeded -> Version = 1"
    ActiveEntity --> LockedCas : "ExecuteCasAsync acquires RefCountedLock"
    LockedCas --> ActiveEntity : "ExpectedVersion matches -> Version = N + 1"
    LockedCas --> ConflictState : "Version mismatch -> ConcurrencyConflict"
    ConflictState --> ResolvedState : "IConcurrencyConflictResolver resolves"
    ResolvedState --> ActiveEntity : "Merged or RefreshedAndRetried"
    ConflictState --> RejectedState : "RejectConflictResolver"
    RejectedState --> [*] : "Result.Failure or HTTP 409"
    ActiveEntity --> DeletedState : "Deleted -> ActualVersion.NotFound"
    DeletedState --> [*]
```

### 2.5. Structural Contract Model

```mermaid
classDiagram
    class IVersionedEntity {
        +long Version
    }
    class IMutableVersionedEntity {
        +long Version
    }
    class IConcurrencyAware {
        +IConcurrencyToken ConcurrencyToken
    }
    class IConcurrencyController {
        +VerifyVersion()
        +VerifyToken()
        +ExecuteCasAsync()
    }
    class IConcurrencyChecker {
        +CheckVersion()
        +CheckToken()
    }
    class IConcurrencyConflictResolver {
        +ResolveAsync()
    }
    IMutableVersionedEntity --|> IVersionedEntity
    ConcurrencyController ..|> IConcurrencyController
    OptimisticConcurrencyChecker ..|> IConcurrencyChecker
    ConcurrencyController --> IConcurrencyChecker
    RejectConflictResolver ..|> IConcurrencyConflictResolver
    LastWriteWinsConflictResolver ..|> IConcurrencyConflictResolver
    DelegateConflictResolver ..|> IConcurrencyConflictResolver
    RefreshAndRetryConflictResolver ..|> IConcurrencyConflictResolver
```

### 2.6. Error Classification & Resolution Decision Tree

```mermaid
flowchart TD
    Outcome["Write or CAS Outcome"] --> HasConflict{"Conflict or DbException?"}
    HasConflict -- "No (rowsAffected == 1)" --> SuccessPath["ConcurrencyDiagnostics.RecordSuccess and Result.Success"]
    HasConflict -- "Yes (0 rows or DbException)" --> Classifier["Dialect Classifier or VersionMismatch"]
    Classifier --> Kind{"ConcurrencyConflictClassification"}
    Kind -- "Transient or Retryable" --> RetryBoundary["Outer Resilience Policy (EricksonLopez.Resilience)"]
    Kind -- "StaleState" --> ResolverCheck["IConcurrencyConflictResolver.ResolveAsync"]
    Kind -- "NonRetryable or Fatal" --> FailBoundary["ConcurrencyErrors.FromConflict or HTTP 409 ProblemDetails"]
    ResolverCheck --> Resolved{"IsResolved?"}
    Resolved -- "true" --> SuccessPath
    Resolved -- "false" --> FailBoundary
```

---

## 3. Zero-Allocation & Native AOT Guarantees

1. **Readonly Record Structs**: `ConcurrencyVersion`, `ConcurrencyVersion<TEntity>`, `ConcurrencyToken`, `ExpectedVersion`, `ActualVersion`, `XminConcurrencyToken`, and `OracleRowScnToken` are value types that incur zero heap allocation during comparisons, equality checks, and method passing.
2. **Trim Analyzers & AOT Safety**:
   - `EnableTrimAnalyzer=true` and `TreatWarningsAsErrors=true` enforced across all source assemblies.
   - `[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)]` applied to DI resolver registrations.
   - `ConcurrencyProblemDetailsJsonContext` provides source-generated `System.Text.Json` metadata for HTTP 409 responses (`12/13` packages are 100% Native AOT compatible; `Dapper 2.1.x` relies on runtime `Reflection.Emit`).
3. **Allocation-Light Mediator Behaviors**: `ConcurrencyBehavior<TRequest, TResponse>` is a `sealed class` operating directly on generic `INext<TResponse>` struct continuations, with closed-generic `AddConcurrencyMediatorBehavior<TRequest, TResponse>()` for Native AOT value-type responses.

---

## 4. Immutability & Thread Safety

- All tokens, versions, and conflict models are deeply immutable.
- Checkers and conflict classifiers are thread-safe and stateless (`OptimisticConcurrencyChecker.Instance`, dialect classifiers).
- In-memory CAS transitions in `ConcurrencyController` use `System.Threading.Lock` stripe partitioning, bounded `RefCountedLock` pooling (`MaxPooledLocks = 4096`), `AsyncLocal<ReentrancyNode?>` reentrancy guards, and cooperative disposal cancellation (`_disposeCts`).

---

## 5. Distributed OCC, CAS & Fencing Guarantees `(a)–(e)`

`EricksonLopez.Concurrency` separates **optimistic conflict detection and in-process CAS** from cross-node advisory locking (`EricksonLopez.DistributedLock`, `ADR-002`) and outer retry orchestration (`EricksonLopez.Resilience`, `ADR-001`):

1. **(a) Preconditions**:
   - Callers must pass an explicit `ExpectedVersion` (`Specific(v)`, `New`, `Exists`, or `Any`); `default(ExpectedVersion)` evaluates to `Specific(0)` and `ConcurrencyDapperExtensions.ExecuteOptimisticAsync` rejects `ExpectedVersion.Any` with `ArgumentException` to block accidental unconditioned writes.
   - `entityId` must be non-whitespace (`ArgumentException.ThrowIfNullOrWhiteSpace`); `OptimisticUpdateBuilder.BuildVersionedUpdate` validates ASCII SQL identifiers (`[A-Za-z0-9_.]`) and rejects orphan `tenantParam` when `tenantColumn` is `null`; `ConcurrencyController.ExecuteCasAsync` forbids recursive calls for the same `entityId` on the same async flow (`AsyncLocal<ReentrancyNode?>`).
2. **(b) Consistency Boundary**:
   - **Database Persistence (`ConcurrencyDapperExtensions`)**: Single-statement conditional SQL (`UPDATE ... SET ..., version = version + 1 WHERE id = @Id AND version = @ExpectedVersion`) eliminates TOCTOU windows between `SELECT` and `UPDATE` within a single ACID row lock (`rowsAffected == 1` succeeds; `0` returns `ConcurrencyConflict`; `< 0` or `> 1` throws `InvalidOperationException`).
   - **In-Memory CAS (`ConcurrencyController`)**: Enforces mutual exclusion per `entityId` within a single process via stripe-partitioned `RefCountedLock` (`SemaphoreSlim(1, 1)`), checking `ExpectedVersion`, executing `mutate`, verifying TOCTOU version parity, and advancing `checked(Value + 1)`. In-memory CAS does not coordinate across separate OS processes (`EricksonLopez.DistributedLock` handles cross-node leases and fencing tokens).
3. **(c) Failure Model (`Result` vs Fatal)**:
   - Expected concurrency conflicts are non-throwing data values (`bool` + `[NotNullWhen(false)] out ConcurrencyConflict?`, `CasResult<TEntity>`, `ConcurrencyConflict?`), projected by `EricksonLopez.Concurrency.Result` (`ConcurrencyErrors.FromConflict`, `ToResult()`) into `ErrorType.Conflict` with explicit retryability (`Transient` for deadlocks/serialization/stale state vs `Permanent` for `NonRetryable`/`Fatal`).
   - Configuration/guard violations (`ArgumentException`, `ConcurrencyConfigurationException`, `InvalidOperationException` on reentrancy or multi-row updates, `ObjectDisposedException`, `TimeoutException`, `OperationCanceledException`) fail fast.
4. **(d) Temporal, Monotonic & Timeout Semantics**:
   - `ConcurrencyVersion.Next()` enforces `checked(Value + 1)` (`OverflowException` on `long.MaxValue` rather than wrap-around). Native tokens (`XminConcurrencyToken`, `SqlServerRowVersionToken`, `OracleRowScnToken`) delegate monotonic change tracking to the database engine.
   - `ConcurrencyOptions.DefaultMaxAcquisitionTimeout` (`10s`) and `DefaultMaxExecutionTimeout` (`30s`) bound lock waits and `mutate` execution while preserving caller cancellation (`OperationCanceledException`) separately from `TimeoutException`.
5. **(e) Safety & Liveness Guarantees**:
   - **Safety**: Under database ACID row locks or single-process `ExecuteCasAsync`, at most one writer succeeds for a given `ExpectedVersion`; all concurrent writers observing stale state fail deterministically (`VersionMismatch` / `409 Conflict`).
   - **Liveness**: Striped lock partitioning avoids global lock bottlenecks, `MaxPooledLocks` (`4096`) bounds idle semaphore retention, `Dispose()` drains active holders safely via `_disposeCtsRefCount`, and dialect classifiers distinguish transient engine codes (`40001`, `40P01`, `1205`, `1213`, `ORA-00060`, `SQLITE_BUSY`) so outer resilience policies can retry safely with backoff/jitter.
