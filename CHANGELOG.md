# Changelog

All notable changes to `EricksonLopez.Concurrency` will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [3.0.0] - 2026-12-28
### Breaking Changes
- **BC-013: Concurrent Disposal Barrier Aborting In-Flight `ExecuteCasAsync` Waiters (`CON-RACE-001`, `CON-KEYED-001`)**
  - **Component**: `ConcurrencyController.Dispose` (`src/EricksonLopez.Concurrency/Controllers/ConcurrencyController.cs:29-32,245,276-297,417-476`)
  - **Previous State**: Calling `Dispose()` while threads were queued or about to invoke `mutate` in `ExecuteCasAsync` could either dispose active `SemaphoreSlim` instances prematurely or permit post-disposal mutations.
  - **Current State**: Ref-counts `_disposeCts` (`_disposeCtsRefCount`) and links `_disposeToken` into semaphore acquisition and mutation execution, aborting queued and pre/post-mutation callers with `OperationCanceledException` / `ObjectDisposedException` while deferring `RefCountedLock` disposal until the last active holder exits.
  - **Impact**: Callers invoking or awaiting `ExecuteCasAsync` concurrently with `ConcurrencyController.Dispose()` now abort immediately with `OperationCanceledException` or `ObjectDisposedException`.
  - **Migration**: Drain in-flight application requests prior to disposing `ConcurrencyController` or handle `OperationCanceledException`/`ObjectDisposedException` during host shutdown.
    ```csharp
    using System;
    using System.Threading.Tasks;
    using EricksonLopez.Concurrency.Abstractions;
    using EricksonLopez.Concurrency.Controllers;

    // Before: Queued callers could enter or complete mutations during controller disposal
    controller.Dispose();

    // After: Drain in-flight callers prior to disposal or handle cancellation/disposal exceptions
    try
    {
        await controller.ExecuteCasAsync(entity, ExpectedVersion.Specific(entity.Version), "key", static (e, _) => ValueTask.FromResult(e));
    }
    catch (Exception ex) when (ex is ObjectDisposedException or OperationCanceledException)
    {
        // Controller disposed during in-flight execution
    }
    ```

- **BC-014: Per-Instance Reentrancy Isolation and Caller Cancellation Preservation in `ExecuteCasAsync` (`CON-ASYNC-001`, `CON-ASYNC-002`)**
  - **Component**: `ConcurrencyController.ExecuteCasAsync` (`src/EricksonLopez.Concurrency/Controllers/ConcurrencyController.cs:34,227-233,286-297`)
  - **Previous State**: Reentrancy tracking was static across controller instances, and caller `CancellationToken` cancellation coinciding with mutation timeout handling could be masked as `TimeoutException`.
  - **Current State**: Scopes `_activeEntityLocks` per `ConcurrencyController` instance and only translates `OperationCanceledException` to `TimeoutException` when `executionTimeoutCts.IsCancellationRequested && !cancellationToken.IsCancellationRequested && !_disposeToken.IsCancellationRequested`, additionally re-checking `executionTimeoutCts` and null mutation returns after `mutate` finishes.
  - **Impact**: Callers canceling `cancellationToken` during `ExecuteCasAsync` deterministically receive `OperationCanceledException` rather than `TimeoutException`, while nested calls across distinct `ConcurrencyController` instances are permitted.
  - **Migration**: Catch `OperationCanceledException` for caller-initiated cancellations and `TimeoutException` strictly for `DefaultMaxExecutionTimeout` breaches.
    ```csharp
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using EricksonLopez.Concurrency.Abstractions;
    using EricksonLopez.Concurrency.Controllers;

    // Before: Caller cancellation token could be masked as TimeoutException
    // In-flight cancellation during CAS wait threw TimeoutException

    // After: Caller token cancellation deterministically preserves OperationCanceledException
    using var cts = new CancellationTokenSource();
    try
    {
        await controller.ExecuteCasAsync(entity, ExpectedVersion.Specific(entity.Version), "key", static (e, _) => ValueTask.FromResult(e), cts.Token);
    }
    catch (OperationCanceledException) when (cts.IsCancellationRequested)
    {
        // Caller cancellation preserved without TimeoutException masking
    }
    ```

- **BC-015: Downstream Ecosystem Dependency Upgrades (`EricksonLopez.Result` `4.0.0`, `EricksonLopez.Mediator` `3.0.0`)**
  - **Component**: `EricksonLopez.Concurrency.Result`, `EricksonLopez.Concurrency.Mediator`, `EricksonLopez.Concurrency` (`Directory.Packages.props:9-10`, `src/EricksonLopez.Concurrency/EricksonLopez.Concurrency.csproj:16-19`)
  - **Previous State**: Depended on `EricksonLopez.Result` `3.0.0` and `EricksonLopez.Mediator` `2.0.0`, and `EricksonLopez.Concurrency` pulled `OpenTelemetry.Api` and `Microsoft.Extensions.Logging.Abstractions`.
  - **Current State**: Upgraded package floors to `EricksonLopez.Result` `4.0.0` and `EricksonLopez.Mediator` `3.0.0`, and removed unused `OpenTelemetry.Api` and `Microsoft.Extensions.Logging.Abstractions` NuGet dependencies from `EricksonLopez.Concurrency` (telemetry runs purely via BCL `System.Diagnostics`).
  - **Impact**: Applications referencing `EricksonLopez.Result` `3.x` or `EricksonLopez.Mediator` `2.x` encounter NuGet dependency conflicts or binary incompatibilities when upgrading, and apps relying on `EricksonLopez.Concurrency` to pull `OpenTelemetry.Api` or `Microsoft.Extensions.Logging.Abstractions` transitively fail restore/compile.
  - **Migration**: Upgrade consuming applications to `EricksonLopez.Result` `4.0.0` and `EricksonLopez.Mediator` `3.0.0` (and add explicit `OpenTelemetry.Api` / `Microsoft.Extensions.Logging.Abstractions` references if needed). See `docs/migration-v3.md`.
    ```csharp
    using EricksonLopez.Concurrency.Abstractions;
    using EricksonLopez.Concurrency.Result;
    using EricksonLopez.Result;

    // Before: Consumed Result 3.0.0 and Mediator 2.0.0 transitive contracts
    // <PackageReference Include="EricksonLopez.Result" Version="3.0.0" />
    // <PackageReference Include="EricksonLopez.Mediator" Version="2.0.0" />

    // After: Targets Result 4.0.0 and Mediator 3.0.0 explicitly
    Result<OrderEntity> result = ConcurrencyResultExtensions.FromRowsAffected(1, order, order.Id, expectedVersion: 1);
    ```

- **BC-016: Strict Single-Row Validation in `ConcurrencyResultExtensions.FromRowsAffected`**
  - **Component**: `ConcurrencyResultExtensions.FromRowsAffected` (`src/EricksonLopez.Concurrency.Result/ConcurrencyResultExtensions.cs:79-138`)
  - **Previous State**: Any `rowsAffected > 0` returned success (`Result.Success()` / `Result<T>.Success(entity)`), and negative values (such as SQL Server `SET NOCOUNT ON` returning `-1`) returned conflict failure.
  - **Current State**: Requires strictly `rowsAffected == 1` for success and `rowsAffected == 0` for `Concurrency.VersionMismatch`; any value `< 0` or `> 1` throws `InvalidOperationException` with an explicit `SET NOCOUNT OFF` diagnostic when negative.
  - **Impact**: Queries returning negative row counts (e.g., under `SET NOCOUNT ON`) or affecting multiple rows now throw `InvalidOperationException` instead of returning a silent conflict or success.
  - **Migration**: Ensure optimistic SQL updates target a single row by primary key and keep `SET NOCOUNT OFF` active on SQL Server connections.
    ```csharp
    using EricksonLopez.Concurrency.Result;
    using ResultInstance = EricksonLopez.Result.Result;

    // Before: rowsAffected == -1 (SET NOCOUNT ON) returned Result failure instead of throwing; > 1 returned Success
    ResultInstance legacyOutcome = ConcurrencyResultExtensions.FromRowsAffected(2, "order-1", "Order", expectedVersion: 1);

    // After: Strictly requires rowsAffected == 1 (success) or 0 (conflict); < 0 or > 1 throws InvalidOperationException
    ResultInstance validOutcome = ConcurrencyResultExtensions.FromRowsAffected(1, "order-1", "Order", expectedVersion: 1);
    ```

- **BC-017: Fail-Closed Validation on `ExpectedVersion.Any` in `ExecuteOptimisticAsync` and Orphan `tenantParam` in `OptimisticUpdateBuilder`**
  - **Component**: `ConcurrencyDapperExtensions.ExecuteOptimisticAsync` (`src/EricksonLopez.Concurrency.Dapper/ConcurrencyDapperExtensions.cs:52`), `OptimisticUpdateBuilder.BuildVersionedUpdate` (`src/EricksonLopez.Concurrency.Dapper/OptimisticUpdateBuilder.cs:24-39`)
  - **Previous State**: `ExecuteOptimisticAsync` accepted `ExpectedVersion.Any`, and `BuildVersionedUpdate` silently ignored `tenantParam` when `tenantColumn` was `null`.
  - **Current State**: Passing `ExpectedVersion.Any` to `ExecuteOptimisticAsync` throws `ArgumentException` (use `Specific`, `New`, or `Exists`), and passing non-null `tenantParam` with `tenantColumn: null` throws `ArgumentException`.
  - **Impact**: Callers passing `ExpectedVersion.Any` to `ExecuteOptimisticAsync` or supplying a non-null `tenantParam` without a `tenantColumn` now fail fast with `ArgumentException`.
  - **Migration**: Supply an explicit `ExpectedVersion` (`Specific`, `New`, or `Exists`) to `ExecuteOptimisticAsync` and pass a non-null `tenantColumn` whenever `tenantParam` is specified.
    ```csharp
    using System.Data;
    using EricksonLopez.Concurrency.Abstractions;
    using EricksonLopez.Concurrency.Dapper;

    // Before: ExpectedVersion.Any and orphan tenantParam were silently accepted
    // await connection.ExecuteOptimisticAsync(sql, param, ExpectedVersion.Any, "1", "Order");
    // OptimisticUpdateBuilder.BuildVersionedUpdate("Orders", "Status = @Status", "Id", "Version", tenantColumn: null, tenantParam: "TenantId");

    // After: Supply constrained ExpectedVersion and matching tenantColumn with tenantParam
    string updateSql = OptimisticUpdateBuilder.BuildVersionedUpdate("Orders", "Status = @Status", "Id", "Version", tenantColumn: "TenantId", tenantParam: "TenantId");
    await connection.ExecuteOptimisticAsync(updateSql, new { Status = "Paid", Id = "1", Version = 1, TenantId = "t-1" }, ExpectedVersion.Specific(1), "1", "Order");
    ```

- **BC-018: RFC 9110 Header Hardening & Native AOT Serialization in `EricksonLopez.Concurrency.AspNetCore`**
  - **Component**: `ConcurrencyHttpExtensions` (`src/EricksonLopez.Concurrency.AspNetCore/Extensions/ConcurrencyHttpExtensions.cs:45-120`), `ConcurrencyConflictHttpResult`, `ConcurrencyConflictMiddleware`
  - **Previous State**: `SetConcurrencyETag` did not reject control characters or embedded double quotes, `GetExpectedConcurrencyVersion` did not map wildcard `If-Match: *` / `If-None-Match: *`, and conflict responses delegated to reflection-dependent `Results.Problem`.
  - **Current State**: `SetConcurrencyETag` throws `ArgumentException` on control characters (`< 0x20`, `0x7F`, CR/LF) or `"`; `GetExpectedConcurrencyVersion` maps `If-Match: *` to `ExpectedVersion.Exists` and `If-None-Match: *` to `ExpectedVersion.New`; responses serialize directly via source-generated `ConcurrencyProblemDetailsJsonContext`.
  - **Impact**: Malformed ETag strings containing control characters or quotes now throw `ArgumentException`, wildcard precondition headers resolve to `Exists` / `New`, and conflict responses serialize without runtime reflection.
  - **Migration**: Ensure generated ETag strings exclude control characters and double quotes, and handle `ExpectedVersion.Exists` / `ExpectedVersion.New` when reading wildcard HTTP preconditions.
    ```csharp
    using EricksonLopez.Concurrency.Abstractions;
    using EricksonLopez.Concurrency.AspNetCore.Extensions;
    using Microsoft.AspNetCore.Http;

    // Before: Quoted/control-char ETags were emitted unvalidated and If-Match: * returned null
    // httpContext.Response.SetConcurrencyETag(ConcurrencyToken.From("v1\"bad"));

    // After: Sanitized tokens required; wildcard If-Match maps to ExpectedVersion.Exists
    httpContext.Response.SetConcurrencyETag(ConcurrencyToken.From("v1"));
    ExpectedVersion? expected = httpContext.Request.GetExpectedConcurrencyVersion();
    ```

- **BC-019: Dialect Classifier Hardening & `FakeConcurrencyController` Liskov Parity**
  - **Component**: `MySqlConcurrencyErrorClassifier`, `MariaDbConcurrencyErrorClassifier`, `OracleConcurrencyErrorClassifier`, `SqliteConcurrencyErrorClassifier`, `FakeConcurrencyController` (`src/EricksonLopez.Concurrency.Testing/FakeConcurrencyController.cs:252-330`)
  - **Previous State**: MySQL/MariaDB error `3572` and Oracle `ORA-30006` were not classified as `LockUnavailable`, SQLite `IsConstraintViolation` matched non-uniqueness constraint codes, and `FakeConcurrencyController` omitted `entityId` whitespace and null `mutate` return guards.
  - **Current State**: `MySql`/`MariaDb` classify Error `3572` (`ER_LOCK_NOWAIT`) as `LockUnavailable`; `Oracle` classifies `ORA-30006` as `LockUnavailable`; `Sqlite` restricts `IsConstraintViolation` to uniqueness extended codes (`19`, `1555`, `2067`, `2579`) excluding `CHECK`/`NOT NULL`/`FK`; `FakeConcurrencyController` enforces `ThrowIfNullOrWhiteSpace(entityId)` and `null` mutate return guard.
  - **Impact**: Provider lock-wait errors now map to `LockUnavailable`, SQLite `CHECK`/`NOT NULL`/`FK` failures no longer masquerade as concurrency conflicts, and `FakeConcurrencyController` throws `ArgumentException` / `InvalidOperationException` on invalid inputs.
  - **Migration**: Handle `ConcurrencyConflictType.LockUnavailable` for MySQL `3572` / Oracle `ORA-30006` retries and ensure `FakeConcurrencyController` callers supply non-whitespace `entityId` values and non-null `mutate` results.
    ```csharp
    using System;
    using System.Threading.Tasks;
    using EricksonLopez.Concurrency.Abstractions;
    using EricksonLopez.Concurrency.Testing;

    // Before: FakeConcurrencyController permitted whitespace entityId and null mutation results
    var fake = new FakeConcurrencyController();

    // After: Enforces Liskov parity with ConcurrencyController (non-whitespace id, non-null entity)
    await fake.ExecuteCasAsync(entity, ExpectedVersion.Specific(1), "order-1", static (e, _) => ValueTask.FromResult(e));
    ```

- **BC-020: Pure `.NET 10 LTS` Runtime Baseline (`net10.0`)**
  - **Component**: `Directory.Build.props`, all `13` production packages, test suites, benchmarks, and showcase
  - **Previous State**: Multi-targeted `net8.0`, `net9.0`, and `net10.0`, and relied on `NetArchTest.Rules` in `EricksonLopez.Concurrency.ArchitectureTests`.
  - **Current State**: Targets pure `net10.0` (`C# 14.0`, `AnalysisLevel=10.0-recommended`), adopts first-class `System.Threading.Lock` in `ConcurrencyController`, `DapperConcurrencyServiceCollectionExtensions`, and `FakeConcurrencyController`, and replaces `NetArchTest.Rules` with zero-dependency BCL `System.Reflection` architecture assertions.
  - **Impact**: Applications targeting EOL `net8.0` or `net9.0` frameworks cannot consume `3.0.0` packages.
  - **Migration**: Upgrade consuming applications and build pipelines to `.NET 10.0 LTS` (`net10.0`).
    ```csharp
    using System;
    using System.Runtime.InteropServices;

    // Before: Multi-targeted net8.0;net9.0;net10.0 with #if NET9_0_OR_GREATER lock polyfills
    // <TargetFrameworks>net8.0;net9.0;net10.0</TargetFrameworks>

    // After: Pure .NET 10 LTS (net10.0) runtime baseline with C# 14 and System.Threading.Lock
    if (!RuntimeInformation.FrameworkDescription.Contains(".NET 10", StringComparison.Ordinal))
    {
        throw new PlatformNotSupportedException("EricksonLopez.Concurrency 3.0.0 requires .NET 10.0 or later.");
    }
    ```

- **BC-021: Strict Input & Configuration Validation in `ConcurrencyController`, `ConcurrencyConflict.TokenMismatch`, and Provider Lock Extensions**
  - **Component**: `ConcurrencyController` (`src/EricksonLopez.Concurrency/Controllers/ConcurrencyController.cs:77-85`), `ConcurrencyConflict.TokenMismatch` (`src/EricksonLopez.Concurrency.Abstractions/ConcurrencyConflict.cs:167-176`), `SqlServerLockExtensions.WithSqlServerTableHint` (`src/EricksonLopez.Concurrency.SqlServer/SqlServerLockExtensions.cs:19-46`), `PostgreSqlLockExtensions`, `MySqlLockExtensions`, `MariaDbLockExtensions`, `OracleLockExtensions`
  - **Previous State**: Negative timeouts in `ConcurrencyOptions` failed only during semaphore waits (`ArgumentOutOfRangeException`), `ConcurrencyConflict.TokenMismatch` dereferenced null `expected` with `NullReferenceException`, `WithSqlServerTableHint` interpolated arbitrary characters into table hints, and `WithLock`/`WithMySqlLock`/`WithMariaDbLock`/`WithOracleLock` accepted semicolon-only SQL strings (`";;"`).
  - **Current State**: `ConcurrencyController` constructors throw `ConcurrencyConfigurationException` on negative acquisition/execution timeouts (`!= Timeout.InfiniteTimeSpan`); `ConcurrencyConflict.TokenMismatch` (and `ConcurrencyErrors.TokenMismatch`) enforce `ArgumentNullException.ThrowIfNull(expected)`; `WithSqlServerTableHint` restricts identifiers to `[A-Za-z0-9_.[\]#]` (`ArgumentException`); provider lock extensions throw `ArgumentException` when SQL consists solely of semicolons or whitespace.
  - **Impact**: Callers supplying negative timeouts, null expected tokens, unvalidated SQL table characters, or semicolon-only SQL strings fail fast with `ConcurrencyConfigurationException`, `ArgumentNullException`, or `ArgumentException`.
  - **Migration**: Validate timeout options (`>= TimeSpan.Zero` or `Timeout.InfiniteTimeSpan`), pass non-null `IConcurrencyToken` instances to `TokenMismatch`, and supply valid non-empty SQL statements/table identifiers.
    ```csharp
    using System;
    using EricksonLopez.Concurrency.Abstractions;
    using EricksonLopez.Concurrency.Controllers;
    using EricksonLopez.Concurrency.DependencyInjection;
    using EricksonLopez.Concurrency.SqlServer;

    // Before: Negative timeouts threw later on SemaphoreSlim.WaitAsync and unsafe table chars passed through
    // var badController = new ConcurrencyController(new ConcurrencyOptions { DefaultMaxAcquisitionTimeout = TimeSpan.FromSeconds(-1) });
    // string badHint = "Orders; DROP TABLE Orders--".WithSqlServerTableHint(SqlServerLockMode.UpdLockRowLock);

    // After: Fail-closed validation at construction / call boundaries
    var controller = new ConcurrencyController(new ConcurrencyOptions { DefaultMaxAcquisitionTimeout = TimeSpan.FromSeconds(10) });
    string lockedTable = "dbo.Orders".WithSqlServerTableHint(SqlServerLockMode.UpdLockRowLock);
    ConcurrencyConflict conflict = ConcurrencyConflict.TokenMismatch("order-1", "Order", ConcurrencyToken.From("v1"));
    ```

- **BC-022: Error Mapping & Numeric Token Ordering in `ConcurrencyErrors.FromConflict` and `SqlServerRowVersionToken.CompareTo`**
  - **Component**: `ConcurrencyErrors.FromConflict` (`src/EricksonLopez.Concurrency.Result/ConcurrencyErrors.cs:60-85`), `SqlServerRowVersionToken.CompareTo` (`src/EricksonLopez.Concurrency.SqlServer/SqlServerRowVersionToken.cs:117-149`)
  - **Previous State**: `ConcurrencyErrors.FromConflict` fell back to `"Concurrency.Conflict"` for `LockUnavailable` and `AlreadyExists` and mapped `ConcurrencyConflictClassification.StaleState` to `ErrorRetryability.NotApplicable`. `SqlServerRowVersionToken.CompareTo` compared formatted hexadecimal strings via `StringComparison.Ordinal`.
  - **Current State**: `FromConflict` maps `LockUnavailable` to `ConcurrencyErrors.LockUnavailableCode` (`"Concurrency.LockUnavailable"`), `AlreadyExists` to `ConcurrencyErrors.AlreadyExistsCode` (`"Concurrency.AlreadyExists"`), and `StaleState` to `ErrorRetryability.Transient` (allowing reload-and-retry resilience policies). `SqlServerRowVersionToken.CompareTo` compares big-endian unsigned byte magnitudes numerically, ignoring leading zero padding differences unless magnitudes match.
  - **Impact**: Result error matchers expecting generic `"Concurrency.Conflict"` codes or `ErrorRetryability.NotApplicable` on `LockUnavailable`/`AlreadyExists`/`StaleState` observe specific error codes and `Transient` retryability; unequal-length rowversion byte arrays sort numerically rather than lexicographically.
  - **Migration**: Update error code switches to handle `LockUnavailableCode`/`AlreadyExistsCode` and account for `ErrorRetryability.Transient` on `StaleState` conflicts; avoid relying on lexicographic hex ordering for mixed-length rowversion buffers.
    ```csharp
    using EricksonLopez.Concurrency.Abstractions;
    using EricksonLopez.Concurrency.Result;
    using EricksonLopez.Concurrency.SqlServer;
    using EricksonLopez.Result;

    // Before: LockUnavailable fell back to Concurrency.Conflict and StaleState mapped to ErrorRetryability.NotApplicable
    ConcurrencyConflict lockConflict = ConcurrencyConflict.VersionMismatch("1", "Order", ExpectedVersion.Specific(1));
    Error error = ConcurrencyErrors.FromConflict(lockConflict);

    // After: StaleState maps to ErrorRetryability.Transient; rowversion tokens compare numerically
    if (error.Retryability == ErrorRetryability.Transient)
    {
        var older = new SqlServerRowVersionToken([0x20]);
        var newer = new SqlServerRowVersionToken([0x01, 0x00]);
        int order = older.CompareTo(newer); // -1 (0x20 < 0x100 numerically)
    }
    ```

### Added
- `ConcurrencyProblemDetailsJsonContext` for 100% Native AOT RFC 7807 serialization (`EricksonLopez.Concurrency.AspNetCore`).
- `IConcurrencyChecker.CheckToken<TToken>` value-type generic overload eliminating heap boxing on token hot paths (`0 B` allocated).
- `ConcurrencyOptions.MaxPooledLocks` (default `4096`) bounding idle `RefCountedLock` retention in `ConcurrencyController`.
- `LastWriteWinsConflictResolver(bool synchronizeVersionFromActual, bool rejectNonRetryable = true)` overload.
- `UInt32BigIntTypeHandler` (`EricksonLopez.Concurrency.Dapper`) and `RowVersionTypeHandler` (`EricksonLopez.Concurrency.PostgreSql`) for overflow-checked `uint` <-> `BIGINT` mapping.
- `ConcurrencyMediatorServiceCollectionExtensions.AddConcurrencyMediatorBehavior<TRequest, TResponse>()` closed-generic AOT registration overload.

### Fixed
- Comment-safe `FOR UPDATE` appending in `PostgreSqlLockExtensions`, `MySqlLockExtensions`, `MariaDbLockExtensions`, and `OracleLockExtensions` when queries end with `-- ...` line comments.

### Security
- Eliminated HTTP ETag header injection vectors (`SetConcurrencyETag` CRLF/quote validation), SQL hint/lock injection vectors (`WithSqlServerTableHint` allowlisting and semicolon-only rejection), and pinned `System.Security.Cryptography.Pkcs` (`10.0.16`) in `SqlServer` and `Oracle` packages with `NuGetAudit` enabled (`0` CVEs).

## [2.0.0] - 2026-09-24

### Breaking Changes
- **BC-001: Mandatory Version Progression or `IMutableVersionedEntity` Implementation in `ExecuteCasAsync`**
  - **Component**: `ConcurrencyController.ExecuteCasAsync` (`src/EricksonLopez.Concurrency/Controllers/ConcurrencyController.cs:371-382`)
  - **Previous State**: Entities implementing `IVersionedEntity` without mutating their `Version` in the `mutate` delegate succeeded; the controller computed and returned the incremented version in `CasResult<TEntity>`.
  - **Current State**: If an entity does not implement `IMutableVersionedEntity` and its mutation delegate does not produce an instance whose `Version` matches `nextVersion.Value`, `ConcurrencyController.ExecuteCasAsync` throws `InvalidOperationException`.
  - **Impact**: Consumers mutating domain entities or immutable records via `ExecuteCasAsync` where the delegate did not manually advance `Version` receive `InvalidOperationException`.
  - **Migration**: Implement `IMutableVersionedEntity` on mutable entities, or return a new record instance with `Version` incremented (`entity with { Version = entity.Version + 1 }`).
    ```csharp
    // Before: Mutation delegate did not manually increment entity version
    // await controller.ExecuteCasAsync(entity, expected, "order-1", (e, _) => ValueTask.FromResult(e.UpdateStatus("Paid")));

    // After: Advance version via IMutableVersionedEntity or with-expression
    await controller.ExecuteCasAsync(entity, expected, "order-1", (e, _) => ValueTask.FromResult(e with { Status = "Paid", Version = e.Version + 1 }));
    ```

- **BC-002: Fail-Fast Reentrancy Guards on `ConcurrencyController.ExecuteCasAsync`**
  - **Component**: `ConcurrencyController.ExecuteCasAsync` (`src/EricksonLopez.Concurrency/Controllers/ConcurrencyController.cs:207-213`)
  - **Previous State**: Reentrant or nested calls to `ExecuteCasAsync` for the same `entityId` within the same asynchronous flow deadlocked on the entity semaphore.
  - **Current State**: Tracks active entity locks via `AsyncLocal<ReentrancyNode?>` and immediately throws `InvalidOperationException` on nested calls for the same `entityId`.
  - **Impact**: Workflows invoking nested CAS operations on the same entity within domain event handlers or nested delegates throw `InvalidOperationException`.
  - **Migration**: Decouple nested domain operations so CAS transitions on a given aggregate ID execute sequentially at the outer application layer.
    ```csharp
    // Before: Nested CAS calls on the same entityId within async flow deadlocked
    await controller.ExecuteCasAsync(entity, expected, "order-1", async (inner, ct) => {
        await controller.ExecuteCasAsync(inner, expected, "order-1", (sub, _) => ValueTask.FromResult(sub), ct);
        return inner;
    });

    // After: Decouple nested operations and execute sequentially at outer layer
    await controller.ExecuteCasAsync(entity, expected, "order-1", (e, _) => ValueTask.FromResult(e.ApplyStep1()));
    await controller.ExecuteCasAsync(entity, expected.Version + 1, "order-1", (e, _) => ValueTask.FromResult(e.ApplyStep2()));
    ```

- **BC-003: Bounded Timeouts for Lock Acquisition and Mutation in `ExecuteCasAsync`**
  - **Component**: `ConcurrencyController.ExecuteCasAsync` (`src/EricksonLopez.Concurrency/Controllers/ConcurrencyController.cs:225-269`)
  - **Previous State**: `ExecuteCasAsync` waited indefinitely for semaphore acquisition and mutation delegate completion.
  - **Current State**: Enforces `ConcurrencyOptions.DefaultMaxAcquisitionTimeout` (10s) and `DefaultMaxExecutionTimeout` (30s), throwing `TimeoutException` when exceeded.
  - **Impact**: Systems experiencing severe contention or workloads executing long-running mutation delegates receive `TimeoutException`.
  - **Migration**: Configure `DefaultMaxAcquisitionTimeout` and `DefaultMaxExecutionTimeout` via `AddEricksonLopezConcurrency(options => ...)` or move slow external I/O outside the CAS delegate.
    ```csharp
    // Before: Infinite wait on lock acquisition and long-running delegate execution
    // await controller.ExecuteCasAsync(entity, expected, "key", (e, _) => SlowExternalCall(e));

    // After: Configure timeouts and extract slow I/O outside CAS delegate
    var enrichedData = await SlowExternalCallAsync();
    await controller.ExecuteCasAsync(entity, expected, "key", (e, _) => ValueTask.FromResult(e.Apply(enrichedData)));
    ```

- **BC-004: Strict Identifier Validation on `VerifyVersion`, `VerifyToken`, and `ExecuteCasAsync`**
  - **Component**: `ConcurrencyController` (`src/EricksonLopez.Concurrency/Controllers/ConcurrencyController.cs:99-101,147-150,200-203`)
  - **Previous State**: `null`, empty string, or whitespace `entityId` values were passed through without upfront validation.
  - **Current State**: Enforces `ArgumentException.ThrowIfNullOrWhiteSpace(entityId)` across `VerifyVersion`, `VerifyToken`, and `ExecuteCasAsync`.
  - **Impact**: Code paths passing `null`, empty, or whitespace entity identifiers throw `ArgumentException` (`ArgumentNullException`).
  - **Migration**: Ensure all `entityId` arguments passed to `IConcurrencyController` are non-empty, non-whitespace strings.
    ```csharp
    // Before: Permitted null or whitespace entity identifiers
    controller.VerifyVersion(entity, expectedVersion, string.Empty);

    // After: Valid non-empty entity identifier required
    controller.VerifyVersion(entity, expectedVersion, "order-123");
    ```

- **BC-005: Nullable Reference Type Change on `IConcurrencyAware.ConcurrencyToken`**
  - **Component**: `IConcurrencyAware.ConcurrencyToken` (`src/EricksonLopez.Concurrency.Abstractions/IConcurrencyAware.cs:16`)
  - **Previous State**: Declared as non-nullable `IConcurrencyToken ConcurrencyToken { get; }`.
  - **Current State**: Declared as nullable `IConcurrencyToken? ConcurrencyToken { get; }`.
  - **Impact**: Consumers with `<Nullable>enable</Nullable>` and `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` dereferencing `entity.ConcurrencyToken` without null checks fail compilation (`CS8602`).
  - **Migration**: Use null-safe navigation (`entity.ConcurrencyToken?.Value`) or fallback to `ConcurrencyToken.None`.
    ```csharp
    // Before: Non-nullable IConcurrencyToken dereference without null check
    string tokenValue = entity.ConcurrencyToken.Value;

    // After: Null-safe navigation or fallback to ConcurrencyToken.None
    string tokenValue = entity.ConcurrencyToken?.Value ?? string.Empty;
    ```

- **BC-006: Strict Single-Row Requirement in `ExecuteOptimisticAsync` and `ExecuteOptimisticTokenAsync`**
  - **Component**: `ConcurrencyDapperExtensions` (`src/EricksonLopez.Concurrency.Dapper/ConcurrencyDapperExtensions.cs:52`)
  - **Previous State**: When `rowsAffected > 1`, optimistic update methods recorded a success and returned `null`.
  - **Current State**: Throws `InvalidOperationException` when `rowsAffected > 1` (`"Optimistic update affected N rows... Expected exactly 1 row."`).
  - **Impact**: SQL queries or stored procedures updating multiple rows under `ExecuteOptimisticAsync` throw `InvalidOperationException`.
  - **Migration**: Restrict optimistic update `WHERE` clauses to unique primary key + version predicates targeting exactly one row.
    ```csharp
    // Before: Multi-row updates silently treated as success returning null
    await connection.ExecuteOptimisticAsync("UPDATE Orders SET Status = @s", param, expectedVersion, "order-1", "Order");

    // After: Must target exactly one row with primary key and version predicate
    await connection.ExecuteOptimisticAsync("UPDATE Orders SET Status = @s WHERE Id = @id AND Version = @v", param, expectedVersion, "order-1", "Order");
    ```

- **BC-007: Strict Identifier Character Validation in `OptimisticUpdateBuilder.BuildVersionedUpdate`**
  - **Component**: `OptimisticUpdateBuilder` (`src/EricksonLopez.Concurrency.Dapper/OptimisticUpdateBuilder.cs:36`)
  - **Previous State**: Accepted bracketed or quoted SQL identifiers such as `[Orders]` or `"Orders"`.
  - **Current State**: Validates identifiers strictly against ASCII letters, digits, `_`, and `.`, throwing `ArgumentException` on brackets or quotes.
  - **Impact**: Callers passing bracketed or quoted table/column names to `BuildVersionedUpdate` receive `ArgumentException`.
  - **Migration**: Pass unquoted identifiers (e.g., `"Orders"` instead of `"[Orders]"`).
    ```csharp
    // Before: Quoted or bracketed SQL identifiers accepted
    OptimisticUpdateBuilder.BuildVersionedUpdate("[Orders]", "Status = @s", "[Id]", "[Version]");

    // After: Pass clean unquoted alphanumeric identifiers
    OptimisticUpdateBuilder.BuildVersionedUpdate("Orders", "Status = @s", "Id", "Version");
    ```

- **BC-008: Reclassification of Concurrency Conflict Types Across Database Providers**
  - **Component**: Dialect Error Classifiers (`src/EricksonLopez.Concurrency.PostgreSql/PostgreSqlConcurrencyErrorClassifier.cs:40`)
  - **Previous State**: Dialect error classifiers mapped deadlocks, lock timeouts, and unique violations to generic `SerializationFailure` or `Custom`.
  - **Current State**: Maps MariaDB/MySQL `1213` and Oracle `ORA-00060` to `Deadlock`, MariaDB/MySQL `1205`, Oracle `ORA-00054`, SQL Server `1222`, and SQLite `5`/`6` to `LockUnavailable`, and MariaDB/MySQL `1062`, Oracle `ORA-00001`, SQL Server `2601`/`2627`, and SQLite `19` to `AlreadyExists`.
  - **Impact**: Exception handlers or retry policies matching on `conflict.ConflictType` observe specific classifications instead of `SerializationFailure` or `Custom`.
  - **Migration**: Update conflict pattern matching and retry rules to handle `Deadlock`, `LockUnavailable`, and `AlreadyExists`.
    ```csharp
    // Before: Deadlocks and timeouts classified as generic SerializationFailure or Custom
    if (conflict.ConflictType == ConcurrencyConflictType.SerializationFailure) { /* retry */ }

    // After: Pattern match against specific conflict classifications
    if (conflict.ConflictType is ConcurrencyConflictType.Deadlock or ConcurrencyConflictType.LockUnavailable) { /* retry */ }
    ```

- **BC-009: Removal of Transitive `ProjectReference` to `EricksonLopez.Concurrency` Core**
  - **Component**: `EricksonLopez.Concurrency.Result.csproj`, `EricksonLopez.Concurrency.PostgreSql.csproj` (`src/EricksonLopez.Concurrency.Result/EricksonLopez.Concurrency.Result.csproj:14`)
  - **Previous State**: Installing `EricksonLopez.Concurrency.Result` or `EricksonLopez.Concurrency.PostgreSql` transitively pulled in `EricksonLopez.Concurrency`.
  - **Current State**: Satellite packages reference only `EricksonLopez.Concurrency.Abstractions`.
  - **Impact**: Projects relying on transitive core types (`ConcurrencyController`, `ConcurrencyOptions`) fail compilation (`CS0246`).
  - **Migration**: Add an explicit `<PackageReference Include="EricksonLopez.Concurrency" Version="2.0.0" />`.
    ```csharp
    // Before: Transitive dependency on EricksonLopez.Concurrency core
    // <PackageReference Include="EricksonLopez.Concurrency.Result" Version="1.0.0" />

    // After: Explicitly reference EricksonLopez.Concurrency core package
    // <PackageReference Include="EricksonLopez.Concurrency" Version="2.0.0" />
    // <PackageReference Include="EricksonLopez.Concurrency.Result" Version="2.0.0" />
    ```

- **BC-010: Trailing Semicolon Removal in `OracleLockExtensions.WithLock` and `WithOracleLockWait`**
  - **Component**: `OracleLockExtensions` (`src/EricksonLopez.Concurrency.Oracle/OracleLockExtensions.cs:45`)
  - **Previous State**: Appended a trailing semicolon `;` to generated SQL lock queries.
  - **Current State**: Emits SQL without a trailing semicolon to prevent `ORA-00911` in ODP.NET.
  - **Impact**: Consumers or tests asserting a trailing semicolon on Oracle lock query strings fail string comparison.
  - **Migration**: Update SQL string assertions to expect statements without trailing semicolons.
    ```csharp
    // Before: Generated SQL ended with trailing semicolon
    // "SELECT * FROM Orders WHERE Id = :id FOR UPDATE;"

    // After: Generated SQL omits trailing semicolon preventing ORA-00911
    // "SELECT * FROM Orders WHERE Id = :id FOR UPDATE"
    ```

- **BC-011: Direct Byte Span Equality in `SqlServerRowVersionToken.Equals`**
  - **Component**: `SqlServerRowVersionToken` (`src/EricksonLopez.Concurrency.SqlServer/SqlServerRowVersionToken.cs:38`)
  - **Previous State**: Compared hexadecimal strings so `default(SqlServerRowVersionToken)` equaled `new SqlServerRowVersionToken(Array.Empty<byte>())`.
  - **Current State**: Compares raw byte spans; uninitialized `default` (`_bytes == null`) and empty byte array (`_bytes == []`) no longer compare equal.
  - **Impact**: Code comparing `default(SqlServerRowVersionToken)` against empty byte tokens observes `false`.
  - **Migration**: Initialize `SqlServerRowVersionToken` instances consistently with 8-byte `rowversion` spans.
    ```csharp
    // Before: default(SqlServerRowVersionToken) equaled empty byte array token
    var defaultToken = default(SqlServerRowVersionToken);
    var emptyToken = new SqlServerRowVersionToken([]);
    bool equal = defaultToken.Equals(emptyToken); // Evaluated true

    // After: Raw byte spans compared; uninitialized does not equal empty array
    bool equal = defaultToken.Equals(emptyToken); // Evaluates false
    ```

- **BC-012: Non-Null Default Value Semantics for `ConcurrencyToken` Properties**
  - **Component**: `ConcurrencyToken` (`src/EricksonLopez.Concurrency.Abstractions/ConcurrencyToken.cs:25`)
  - **Previous State**: `default(ConcurrencyToken)` returned `Value == null` and `TokenKind == null`.
  - **Current State**: Property getters return `Value == string.Empty` and `TokenKind == "None"` on uninitialized structs.
  - **Impact**: Code checking `token.Value is null` or `token.TokenKind is null` on `default(ConcurrencyToken)` evaluates `false`.
  - **Migration**: Check `string.IsNullOrEmpty(token.Value)` or `token == ConcurrencyToken.None`.
    ```csharp
    // Before: default(ConcurrencyToken) returned Value == null and TokenKind == null
    if (token.Value is null) { /* handle missing token */ }

    // After: Check for empty string or ConcurrencyToken.None
    if (string.IsNullOrEmpty(token.Value) || token == ConcurrencyToken.None) { /* handle missing token */ }
    ```

### Added
- **`EricksonLopez.Concurrency.Abstractions`**:
  - `IMutableVersionedEntity`: Contract allowing optimistic concurrency controllers to mutate version state in place on mutable entities.
  - `IConcurrencyController.ExecuteCasAsync`: Synchronous mutation delegate overload (`Func<TEntity, CancellationToken, TEntity>`) with default interface implementation.
- **`EricksonLopez.Concurrency` (Core)**:
  - `ConcurrencyOptions.DefaultMaxAcquisitionTimeout`: Configurable lock acquisition timeout (default 10s) preventing deadlocks during in-memory CAS operations.
  - `ConcurrencyOptions.DefaultMaxExecutionTimeout`: Configurable execution timeout (default 30s) protecting against long-running or stalled mutation delegates.
  - `IDisposable` and `IAsyncDisposable` support on `ConcurrencyController` for deterministic cleanup of pooled resources and lock synchronization primitives.
- **Samples & Quality Automation**:
  - `Showcase Level 11` (`Level11_ComprehensiveApiCoverageDemo.cs`): Executable verification covering complete API contracts, in-memory reentrancy detection, and database dialect error classifications.
  - `scripts/verify-benchmark-gate.ps1` & test suite: Automated PR benchmark regression verification asserting zero allocations on hot paths and latency within thresholds.

### Changed
- **`ConcurrencyController`**:
  - In-memory Compare-And-Swap (`ExecuteCasAsync`) now enforces per-entity mutual exclusion using striped, object-pooled `RefCountedLock` semaphores.
  - Added non-reentrant execution guards via `AsyncLocal<ReentrancyNode>` throwing `InvalidOperationException` upon recursive calls for the same `entityId`.
  - Automatically advances `IMutableVersionedEntity.Version` upon successful mutation, or validates that immutable record delegates produced an incremented version.
- **Mutation Testing**:
  - Transitioned from monolithic `stryker-config.json` to 13 dedicated per-package profiles (`stryker-*-config.json`), maintaining strict 100/98/95 thresholds and concurrency limits.

### Fixed
- **Static Analysis & Hygiene**:
  - Resolved `CA1816` analyzer warnings in `ConcurrencyBenchmarks` and `OptimisticContentionBenchmarks` by sealing types and invoking `GC.SuppressFinalize(this)`.

### Security
- Added deterministic lock acquisition and mutation execution timeout boundaries throwing `TimeoutException`, eliminating threadpool saturation risks under severe in-memory contention.

---

## [1.0.0] - 2026-08-29

### Added
- **`EricksonLopez.Concurrency.Abstractions`**:
  - Zero-allocation `ConcurrencyVersion` and typed `ConcurrencyVersion<TEntity>` `readonly record struct` value types with `ISpanFormattable`, `ISpanParsable`, and monotonic `Next()` transitions.
  - `ExpectedVersion` struct supporting `Specific(version)`, `Any`, `New`, and `Exists` pre-conditions.
  - `ActualVersion` struct with `NotFound` state for optimistic conflict evaluation.
  - `ConcurrencyToken` struct supporting opaque tokens (GUID, Byte array, String, ETag) with `TokenKind` discriminators.
  - Domain contracts: `IVersionedEntity`, `IVersionedEntity<TEntity>`, `IConcurrencyAware`, `IConcurrencyChecker`, `IConcurrencyController`, `IConcurrencyConflictResolver<TEntity>`.
  - Conflict modeling: `ConcurrencyConflict` sealed record with `ConcurrencyConflictType` and `ConcurrencyConflictClassification` (`Transient`, `Retryable`, `NonRetryable`, `StaleState`, `Fatal`).
  - Conflict resolution model: `ConflictResolution<TEntity>` and `ConflictResolutionStrategy` (`Reject`, `LastWriteWinsExplicit`, `MergeDomainSpecific`, `RefreshAndRetry`).
  - Exceptions: `ConcurrencyException`, `ConcurrencyConfigurationException`, `ConcurrencyTokenMismatchException`.
- **`EricksonLopez.Concurrency` (Core)**:
  - `ConcurrencyController` implementing in-memory atomic Compare-And-Swap (`ExecuteCasAsync`), version validation (`VerifyVersion`), and token verification (`VerifyToken`).
  - `OptimisticConcurrencyChecker` zero-allocation singleton evaluator.
  - `ConcurrencyOptions` configuration model and `AddEricksonLopezConcurrency()` dependency injection extensions.
  - Built-in conflict resolvers: `RejectConflictResolver<TEntity>`, `LastWriteWinsConflictResolver<TEntity>`, `DelegateConflictResolver<TEntity>`, `RefreshAndRetryConflictResolver<TEntity>`.
  - Distributed tracing and metrics with OpenTelemetry: `ConcurrencyDiagnostics` (`concurrency.conflicts`, `concurrency.successes`, `concurrency.failures`, `concurrency.merges`, `concurrency.duration`).
- **`EricksonLopez.Concurrency.AspNetCore`**:
  - `ConcurrencyConflictMiddleware`: Middleware pipeline component intercepting unhandled `ConcurrencyException` instances and returning RFC 7807 compliant HTTP 409 Conflict responses with matching `ETag` headers.
  - `ConcurrencyProblemDetails`: Strongly typed RFC 7807 `ProblemDetails` model capturing conflict type, classification, entity metadata, and versions.
  - `ConcurrencyResultExtensions`: Minimal API `IResult` extension method `Results.Extensions.ConcurrencyConflict(conflict)` for functional endpoints without exception throwing.
  - `ConcurrencyHttpExtensions`: HTTP request/response extensions for parsing and setting `If-Match`, `If-None-Match`, and `ETag` headers (`GetExpectedConcurrencyToken`, `GetExpectedConcurrencyVersion`, `SetConcurrencyETag`).
  - `ConcurrencyAspNetCoreServiceCollectionExtensions`: Dependency injection extension `services.AddConcurrencyAspNetCore()`.
- **`EricksonLopez.Concurrency.Testing`**:
  - `FakeConcurrencyController`: High-fidelity, mock-free in-memory test double for `IConcurrencyController` with complete invocation tracking (`VerifyVersionInvocations`, `VerifyTokenInvocations`, `ExecuteCasInvocations`), configurable canned outcomes (`WithSuccess`, `WithConflict`, `WithConflictOnNextWrite`), and programmable custom verification delegates (`WhenVerifyVersion`, `WhenVerifyToken`, `WhenExecuteCas`).
  - `ConcurrencyConflictBuilder`: Fluent test data builder for programmatic construction of `ConcurrencyConflict` instances with custom classifications, timestamps, and metadata.
- **`EricksonLopez.Concurrency.Result`**:
  - Extension methods `ToResult()` translating `CasResult<T>`, `ConcurrencyConflict?`, and `ConflictResolution<T>` into `Result` and `Result<T>` from `EricksonLopez.Result`.
  - `ConcurrencyResultExtensions.FromRowsAffected()` converting database write results into monadic results.
  - `ConcurrencyErrors` factory mapping conflicts into structured `Error` instances with error codes and metadata.
- **`EricksonLopez.Concurrency.Dapper`**:
  - `ConcurrencyDapperExtensions`: `ExecuteOptimisticAsync` and `ExecuteOptimisticTokenAsync` zero-roundtrip conditional SQL execution.
  - `OptimisticUpdateBuilder`: Dynamic SQL generation for optimistic updates with multi-tenancy support (`tenant_id`).
  - `DapperConcurrencyServiceCollectionExtensions`: DI registration extension `services.AddEricksonLopezConcurrencyDapper()`.
- **`EricksonLopez.Concurrency.Mediator`**:
  - `IConcurrencyAwareRequest` and `IConcurrencyAwareRequest<TResponse>` CQRS command contracts.
  - `ConcurrencyBehavior<TRequest, TResponse>` observability pipeline behavior (`sealed class`) for `EricksonLopez.Mediator` utilizing zero-allocation `INext<TResponse>` struct delegates.
  - `ConcurrencyMediatorServiceCollectionExtensions`: DI registration extension `services.AddConcurrencyMediatorBehavior()`.
- **Database Dialect Packages**:
  - `EricksonLopez.Concurrency.PostgreSql`: `XminConcurrencyToken` (`xmin` 32-bit transaction ID), `PostgreSqlConcurrencyErrorClassifier` (SQLSTATE `40001`, `40P01`, `55P03`, `23505`), `PostgreSqlLockExtensions.WithLock` (`FOR UPDATE`, `NOWAIT`, `SKIP LOCKED`, `FOR SHARE`).
  - `EricksonLopez.Concurrency.SqlServer`: `SqlServerRowVersionToken` (8-byte binary `ROWVERSION` / `TIMESTAMP`), `SqlServerErrorClassifier` (Errors `1205`, `3960`, `3961`, `1222`, `2601`, `2627`), `SqlServerLockExtensions.WithSqlServerTableHint` (`UPDLOCK`, `ROWLOCK`, `NOWAIT`, `READPAST`).
  - `EricksonLopez.Concurrency.MySql`: `MySqlConcurrencyErrorClassifier` (Errors `1213`, `1205`, `1062`), `MySqlLockExtensions.WithMySqlLock`.
  - `EricksonLopez.Concurrency.MariaDb`: `MariaDbConcurrencyErrorClassifier`, `MariaDbLockExtensions.WithMariaDbLock`, `WithMariaDbLockWait(seconds)`.
  - `EricksonLopez.Concurrency.Oracle`: `OracleRowScnToken` (64-bit `ORA_ROWSCN`), `OracleConcurrencyErrorClassifier` (`ORA-00060`, `ORA-00054`, `ORA-08177`, `ORA-00001`), `OracleLockExtensions.WithOracleLock`, `WithOracleLockWait(seconds)`.
  - `EricksonLopez.Concurrency.Sqlite`: `SqliteConcurrencyErrorClassifier` (`SQLITE_BUSY` 5, `SQLITE_LOCKED` 6, `SQLITE_CONSTRAINT` 19).
- **Multi-Targeting, Strong Naming & Quality Architecture**:
  - Multi-targeting support for `.NET 8.0` (`net8.0`), `.NET 9.0` (`net9.0`), and `.NET 10.0` (`net10.0`).
  - Strict Native AOT compatibility (`IsAotCompatible = true`, `EnableTrimAnalyzer = true`).
  - Strong naming assembly signing across all assemblies (`EricksonLopez.snk`).
- **Architectural Decision Records (ADRs)**:
  - ADR-001 through ADR-013 documenting the foundational architecture, zero-allocation design, striped CAS lock pooling, database tokens, testing fakes, ASP.NET Core RFC 7807 integration, and conflict resolution lifecycle.
- **Reference & Learning Suite**:
  - `EricksonLopez.Concurrency.Showcase`: Progressive 11-level executable showcase covering conceptual foundations through enterprise architecture.
  - Complete test harness across 16 test projects including unit tests, integration race condition suites, architecture validation (`NetArchTest.Rules`), and Native AOT smoke execution.

[Unreleased]: https://github.com/ericksonlopezf/dotnet-concurrency/compare/v3.0.0...HEAD
[3.0.0]: https://github.com/ericksonlopezf/dotnet-concurrency/compare/v2.0.0...v3.0.0
[2.0.0]: https://github.com/ericksonlopezf/dotnet-concurrency/compare/v1.0.0...v2.0.0
[1.0.0]: https://github.com/ericksonlopezf/dotnet-concurrency/releases/tag/v1.0.0
