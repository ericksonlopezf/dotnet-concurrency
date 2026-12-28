# Migration Guide: Upgrading `EricksonLopez.Concurrency` from `2.0.0` to `3.0.0`

`EricksonLopez.Concurrency` **3.0.0** aligns with `EricksonLopez.Result` **4.0.0** and `EricksonLopez.Mediator` **3.0.0**, hardens Native AOT serialization and HTTP ETag validation, tightens fail-closed database and Dapper invariants, and enforces deterministic disposal/cancellation isolation in `ConcurrencyController`.

---

## 1. Package Upgrades

Update all `EricksonLopez.Concurrency.*` packages together in lockstep (`3.0.0`) along with upstream ecosystem dependencies (`EricksonLopez.Result` `4.0.0` and `EricksonLopez.Mediator` `3.0.0`) in `Directory.Packages.props`:

```xml
<ItemGroup>
  <PackageReference Include="EricksonLopez.Concurrency" />
  <PackageReference Include="EricksonLopez.Concurrency.Result" />
  <PackageReference Include="EricksonLopez.Concurrency.Mediator" />
  <PackageReference Include="EricksonLopez.Result" />
  <PackageReference Include="EricksonLopez.Mediator" />
</ItemGroup>
```

Note: `EricksonLopez.Concurrency` no longer pulls in `OpenTelemetry.Api` or `Microsoft.Extensions.Logging.Abstractions` transitively; it emits telemetry via built-in BCL `System.Diagnostics.ActivitySource` and `System.Diagnostics.Metrics.Meter`.

---

## 2. Behavioral & Contract Breaking Changes

### 2.1. `ConcurrencyController.Dispose()` & Per-Instance Reentrancy (`BC-013`, `BC-014`)
- Disposing `ConcurrencyController` while `ExecuteCasAsync` operations are waiting or running now cancels an internal linked token (`_disposeCts`), aborting queued/pre-mutation callers with `OperationCanceledException` or `ObjectDisposedException` and deferring `SemaphoreSlim` disposal until the final active holder releases.
- Caller-initiated `CancellationToken` cancellations are preserved as `OperationCanceledException` (never masked as `TimeoutException`), and `_activeEntityLocks` reentrancy tracking is scoped per `ConcurrencyController` instance.
- Passing negative `DefaultMaxAcquisitionTimeout` or `DefaultMaxExecutionTimeout` (other than `Timeout.InfiniteTimeSpan`) now throws `ConcurrencyConfigurationException` in the `ConcurrencyController` constructor.

### 2.2. Strict Single-Row Validation in `ConcurrencyResultExtensions.FromRowsAffected` (`BC-016`)
`FromRowsAffected` now matches `ConcurrencyDapperExtensions.ExecuteOptimisticAsync`:
- `rowsAffected == 1` $\rightarrow$ `Result.Success()` / `Result<T>.Success(entity)`
- `rowsAffected == 0` $\rightarrow$ `Result.Failure(ConcurrencyErrors.VersionMismatch(...))`
- `rowsAffected < 0` or `rowsAffected > 1` $\rightarrow$ throws `InvalidOperationException` (including an explicit `SET NOCOUNT OFF` diagnostic when negative).

### 2.3. Fail-Closed Dapper Guards & `uint` Parameter Mapping (`BC-017`)
- `ExecuteOptimisticAsync` rejects `ExpectedVersion.Any` with `ArgumentException`; supply `Specific`, `New`, or `Exists`.
- `OptimisticUpdateBuilder.BuildVersionedUpdate` throws `ArgumentException` if `tenantParam` is supplied when `tenantColumn` is `null`.
- `AddEricksonLopezConcurrencyDapper()` removes Dapper's default `uint`/`uint?` type map entries and registers `UInt32BigIntTypeHandler.Instance` so `uint` row-version parameters map to `DbType.Int64` cleanly across providers such as Npgsql.

### 2.4. ASP.NET Core Native AOT & RFC 9110 Validation (`BC-018`)
- `SetConcurrencyETag` rejects control characters (`< 0x20`, `0x7F`, `\r`, `\n`) and double quotes (`"`) with `ArgumentException`.
- `GetExpectedConcurrencyVersion` maps `If-Match: *` to `ExpectedVersion.Exists` and `If-None-Match: *` (when `If-Match` is absent) to `ExpectedVersion.New`.
- `ConcurrencyConflictMiddleware` and `ConcurrencyConflictHttpResult` serialize `ConcurrencyProblemDetails` directly using `ConcurrencyProblemDetailsJsonContext` (`System.Text.Json` source generation) for zero-reflection Native AOT execution.

### 2.5. Mediator Closed-Generic AOT Registration
For Native AOT deployments where `TResponse` is a value type (such as `Result<T>`), register the behavior with the closed-generic overload:

```csharp
services.AddConcurrencyMediatorBehavior<UpdateOrderCommand, Result<OrderDto>>();
```

### 2.6. Dialect Classifiers & `FakeConcurrencyController` Parity (`BC-019`)
- `MySqlConcurrencyErrorClassifier` and `MariaDbConcurrencyErrorClassifier` now treat `3572` (`ER_LOCK_NOWAIT`) as `IsLockTimeout` / `ConcurrencyConflictType.LockUnavailable`.
- `OracleConcurrencyErrorClassifier` now treats `ORA-30006` as `IsResourceBusy` / `ConcurrencyConflictType.LockUnavailable`.
- `SqliteConcurrencyErrorClassifier.IsConstraintViolation` restricts matching to uniqueness extended codes (`19`, `1555`, `2067`, `2579`) and no longer misclassifies `CHECK`, `NOT NULL`, or `FOREIGN KEY` constraint failures as `AlreadyExists`.
- `FakeConcurrencyController` enforces `ArgumentException.ThrowIfNullOrWhiteSpace(entityId)` and throws `InvalidOperationException` if `mutate` returns `null`, matching `ConcurrencyController`.

### 2.7. Pure `.NET 10 LTS` (`net10.0`) Runtime Baseline (`BC-020`)
- All `13` `EricksonLopez.Concurrency.*` packages target pure `net10.0` (`C# 14.0`) and drop legacy `net8.0` and `net9.0` target frameworks.
- Internal synchronization in `ConcurrencyController`, `DapperConcurrencyServiceCollectionExtensions`, and `FakeConcurrencyController` uses `System.Threading.Lock` (`Lock.EnterScope()`), and architectural boundary verification uses zero-dependency BCL `System.Reflection`.

### 2.8. Strict Input & Configuration Validation (`BC-021`)
- `ConcurrencyController` constructors validate `DefaultMaxAcquisitionTimeout` and `DefaultMaxExecutionTimeout`, throwing `ConcurrencyConfigurationException` when negative and not `Timeout.InfiniteTimeSpan`.
- `ConcurrencyConflict.TokenMismatch` and `ConcurrencyErrors.TokenMismatch` throw `ArgumentNullException` when `expected` is `null`.
- `SqlServerLockExtensions.WithSqlServerTableHint` restricts `tableName` to `[A-Za-z0-9_.[\]#]` (`ArgumentException`), and provider lock extensions (`PostgreSql`, `MySql`, `MariaDb`, `Oracle`) reject semicolon-only SQL strings with `ArgumentException`.

### 2.9. Error Mapping & Numeric Token Ordering (`BC-022`)
- `ConcurrencyErrors.FromConflict` maps `ConcurrencyConflictType.LockUnavailable` to `LockUnavailableCode` (`"Concurrency.LockUnavailable"`), `ConcurrencyConflictType.AlreadyExists` to `AlreadyExistsCode` (`"Concurrency.AlreadyExists"`), and `ConcurrencyConflictClassification.StaleState` to `ErrorRetryability.Transient`.
- `SqlServerRowVersionToken.CompareTo` compares big-endian unsigned byte magnitudes numerically rather than lexicographic hex strings.

---

## 3. Optimistic Concurrency vs. Distributed Locks (`ADR-002` / `ADR-061`)

`EricksonLopez.Concurrency` exclusively handles optimistic version/token detection, conflict classification, and process-local in-memory CAS. For cross-process/cross-node mutual exclusion and fencing-token leases, use [`EricksonLopez.DistributedLock`](https://ericksonlopez.dev/distributedlock).
