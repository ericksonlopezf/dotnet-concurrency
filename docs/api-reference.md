# Technical API Reference (Microsoft Learn Style)

Complete technical reference for the **`EricksonLopez.Concurrency`** ecosystem on **.NET 10 LTS** (`net10.0`), structured under **Microsoft Learn** 12-section contract specifications. Every signature, default value, exception, and behavior maps strictly to [`docs/showcase/api-inventory.md`](showcase/api-inventory.md).

---

## `EricksonLopez.Concurrency.Abstractions.ConcurrencyVersion.Next`

### 1. Signature
```csharp
public ConcurrencyVersion Next()
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| *(None)* | `—` | Instance method operating on the current `ConcurrencyVersion.Value`. | Throws `OverflowException` if `Value == long.MaxValue`. | N/A |

### 3. Returns
`ConcurrencyVersion` — A new immutable `readonly record struct` whose `Value` is `checked(Value + 1)`.

### 4. Exceptions & Failure Contracts
- `OverflowException`: Thrown when incrementing `Value == long.MaxValue` (`checked` arithmetic prevents silent wrap-around to negative numbers).
- Expected operational conflicts are never thrown here; compare versions via `ExpectedVersion.Matches(ConcurrencyVersion)`.

### 5. Remarks
`ConcurrencyVersion` is an immutable, 0-byte heap-allocated value type implementing `IComparable<ConcurrencyVersion>`, `ISpanFormattable`, `ISpanParsable<ConcurrencyVersion>`, and `IParsable<ConcurrencyVersion>`. Thread-safe by immutability and 100% Native AOT compatible.

### 6. Basic Example
```csharp
using EricksonLopez.Concurrency.Abstractions;

var current = ConcurrencyVersion.Initial; // 1
ConcurrencyVersion next = current.Next(); // 2
```

### 7. Advanced Example
```csharp
using System;
using System.Globalization;
using EricksonLopez.Concurrency.Abstractions;

ReadOnlySpan<char> headerSpan = "41".AsSpan();
if (ConcurrencyVersion.TryParse(headerSpan, CultureInfo.InvariantCulture, out ConcurrencyVersion parsed))
{
    ConcurrencyVersion next = parsed.Next();
    ExpectedVersion expected = ExpectedVersion.Specific(next);
}
```

### 8. Best Practices
- Always advance numeric versions using `.Next()` instead of unchecked `version++` arithmetic.

### 9. Performance Profile
`O(1)` time, `0 B` heap allocation on stack-allocated `readonly record struct`.

### 10. Common Errors
- Catching `FormatException` when parsing untrusted HTTP headers with `Parse` instead of using non-throwing `TryParse(ReadOnlySpan<char>, out ConcurrencyVersion)`.

### 11. When to Use
Use for monotonic 64-bit entity version counters in domain aggregates and conditional SQL updates.

### 12. When NOT to Use
Do not expose sequential internal version numbers on public APIs when opaque tokens are required; use `ConcurrencyToken` instead.

---

## `EricksonLopez.Concurrency.Abstractions.ExpectedVersion.Matches`

### 1. Signature
```csharp
public bool Matches(ConcurrencyVersion actual)
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `actual` | `ConcurrencyVersion` | Actual concurrency version discovered in storage or memory. | Non-negative 64-bit integer value. | None (Required) |

### 3. Returns
`bool` — `true` if `actual` satisfies `Kind` (`Any`, `New`, `Exists`, or `Specific`); otherwise `false`.

### 4. Exceptions & Failure Contracts
- Guard exceptions: None (pure value-type evaluation).
- Failure contract: Returns `false` so callers (`IConcurrencyChecker`, `IConcurrencyController`) emit a `ConcurrencyConflict`.

### 5. Remarks
`default(ExpectedVersion)` evaluates to `ExpectedVersionKind.Specific` with `Version = 0`, **not** `ExpectedVersion.Any`. To disable checks explicitly, pass `ExpectedVersion.Any`. Fully thread-safe and Native AOT compatible.

### 6. Basic Example
```csharp
using EricksonLopez.Concurrency.Abstractions;

var expected = ExpectedVersion.Specific(3);
bool ok = expected.Matches(ConcurrencyVersion.From(3));
```

### 7. Advanced Example
```csharp
using EricksonLopez.Concurrency.Abstractions;

bool canInsert = ExpectedVersion.New.Matches(ConcurrencyVersion.None);
bool canUpdate = ExpectedVersion.Exists.Matches(ConcurrencyVersion.From(5));
bool bypass = ExpectedVersion.Any.Matches(ConcurrencyVersion.From(99));
```

### 8. Best Practices
- Prefer `ExpectedVersion.New` over `default(ExpectedVersion)` for readability when enforcing entity creation invariants.

### 9. Performance Profile
`O(1)` branch evaluation, `0 B` heap allocation (~0.31 ns).

### 10. Common Errors
- Assuming `default(ExpectedVersion)` matches any version; it strictly requires version `0`.

### 11. When to Use
Use whenever enforcing optimistic version preconditions in domain services, CQRS commands, or HTTP handlers.

### 12. When NOT to Use
Do not pass `ExpectedVersion.Any` to `ConcurrencyDapperExtensions.ExecuteOptimisticAsync`, which throws `ArgumentException` to prevent unconditioned updates.

---

## `EricksonLopez.Concurrency.Abstractions.ConcurrencyToken.From`

### 1. Signature
```csharp
public static ConcurrencyToken From(Guid tokenValue)
public static ConcurrencyToken From(byte[] bytes)
public static ConcurrencyToken From(string value, string kind = "String")
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `tokenValue` | `Guid` | GUID value formatted with `"N"` specifier (`TokenKind = "Guid"`). | Pure value-type formatting (`N` format, 32 lowercase hex digits). | None (Required) |
| `bytes` | `byte[]` | Binary rowversion/hash bytes formatted as uppercase hex (`TokenKind = "RowVersion"`). | Non-null (`ArgumentNullException`). | None (Required) |
| `value` | `string` | String token value. | `null` normalized to `string.Empty`. | None (Required) |
| `kind` | `string` | Discriminator tag identifying the token format. | Compared during `Equals` (`null` normalized). | `"String"` |

### 3. Returns
`ConcurrencyToken` — Immutable `readonly record struct` wrapping the normalized token value and `TokenKind`.

### 4. Exceptions & Failure Contracts
- `ArgumentNullException`: Thrown by `From(byte[])` when `bytes` is `null`.
- Expected mismatches are evaluated via `IConcurrencyChecker.CheckToken`.

### 5. Remarks
`default(ConcurrencyToken)` guarantees `Value == string.Empty`, `TokenKind == "None"`, and `IsEmpty == true` (`BC-012`). Immutable and Native AOT safe.

### 6. Basic Example
```csharp
using EricksonLopez.Concurrency.Abstractions;

ConcurrencyToken token = ConcurrencyToken.NewGuid();
ConcurrencyToken parsed = ConcurrencyToken.From(token.Value, "Guid");
```

### 7. Advanced Example
```csharp
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.Controllers;

var expected = ConcurrencyToken.From(new byte[] { 0x00, 0x01, 0x02, 0x03 });
var actual = ConcurrencyToken.From("00010203", "RowVersion");
bool matched = OptimisticConcurrencyChecker.Instance.CheckToken<ConcurrencyToken>(
    expected, actual, "CUST-1", "CustomerProfile", out ConcurrencyConflict? conflict);
```

### 8. Best Practices
- Rotate opaque tokens with `ConcurrencyToken.NewGuid()` after every successful write.

### 9. Performance Profile
`O(n)` string/hex encoding for `byte[]` or `Guid`; zero-boxing comparison when passed via `CheckToken<ConcurrencyToken>`.

### 10. Common Errors
- Comparing `ConcurrencyToken` instances with mismatched `TokenKind` discriminators (`Equals` requires both `Value` and `TokenKind` to match).

### 11. When to Use
Use for HTTP `ETag` / `If-Match` headers and opaque concurrency validation.

### 12. When NOT to Use
Do not use when database-native `xmin`, `ROWVERSION`, or `ORA_ROWSCN` parsing is needed; use the dedicated dialect structs (`XminConcurrencyToken`, `SqlServerRowVersionToken`, `OracleRowScnToken`).

---

## `EricksonLopez.Concurrency.Abstractions.ConcurrencyConflict.VersionMismatch`

### 1. Signature
```csharp
public static ConcurrencyConflict VersionMismatch(
    string entityId,
    string entityType,
    ExpectedVersion expected,
    ActualVersion? actual = null,
    string operation = "Update",
    IReadOnlyDictionary<string, string>? metadata = null)
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `entityId` | `string` | Unique entity identifier. | `null` normalized to `string.Empty`. | None (Required) |
| `entityType` | `string` | Entity type discriminator. | `null` normalized to `"Unknown"`. | None (Required) |
| `expected` | `ExpectedVersion` | Expected version precondition specified by caller. | Value-type precondition (`Specific`, `New`, `Exists`, `Any`). | None (Required) |
| `actual` | `ActualVersion?` | Actual version discovered in storage. | `null` when unknown (e.g., 0 rows affected). | `null` |
| `operation` | `string` | Operation name identifying the write step. | Stored as conflict operation context. | `"Update"` |
| `metadata` | `IReadOnlyDictionary<string, string>?` | Optional contextual key-value pairs. | Copied defensively into an ordinal `ReadOnlyDictionary<string, string>`. | `null` |

### 3. Returns
`ConcurrencyConflict` — Immutable `sealed record` with `ConflictType = VersionMismatch` and `Classification = StaleState`.

### 4. Exceptions & Failure Contracts
- Guard exceptions: None on `VersionMismatch`; `TokenMismatch` throws `ArgumentNullException` if `expected` is `null`.
- Failure contract: Carries structured diagnostics converted to `Error` via `ConcurrencyErrors.FromConflict` or HTTP 409 via `ConcurrencyProblemDetails.From`.

### 5. Remarks
Defensively clones `metadata` into an ordinal `ReadOnlyDictionary<string, string>` so callers cannot mutate conflict state post-construction.

### 6. Basic Example
```csharp
using EricksonLopez.Concurrency.Abstractions;

ConcurrencyConflict conflict = ConcurrencyConflict.VersionMismatch(
    "ACC-101", "BankAccount", ExpectedVersion.Specific(1), ActualVersion.From(2));
```

### 7. Advanced Example
```csharp
using System.Collections.Generic;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.Result;
using EricksonLopez.Result;

ConcurrencyConflict conflict = ConcurrencyConflict.VersionMismatch(
    "ACC-101",
    "BankAccount",
    ExpectedVersion.Specific(3),
    ActualVersion.From(4),
    operation: "DebitBalance",
    metadata: new Dictionary<string, string> { ["correlationId"] = "trace-42" });

Error error = ConcurrencyErrors.FromConflict(conflict);
```

### 8. Best Practices
- Attach `correlationId` or `tenantId` in `metadata` so both `Error.Metadata` and `ConcurrencyProblemDetails.Extensions` preserve traceability.

### 9. Performance Profile
Single heap allocation for the conflict record when a collision occurs; zero allocations on the non-conflict path.

### 10. Common Errors
- Using `VersionMismatch` for missing/deleted entities instead of `ConcurrencyConflict.Deleted`.

### 11. When to Use
Use whenever an expected numeric version diverges from persisted state.

### 12. When NOT to Use
Do not use for deleted entities (`Deleted`) or token mismatches (`TokenMismatch`).

---

## `EricksonLopez.Concurrency.Controllers.OptimisticConcurrencyChecker.CheckVersion`

### 1. Signature
```csharp
public bool CheckVersion(
    ExpectedVersion expected,
    ConcurrencyVersion actual,
    string entityId,
    string entityType,
    [NotNullWhen(false)] out ConcurrencyConflict? conflict)
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `expected` | `ExpectedVersion` | Expected version precondition. | Evaluated via `ExpectedVersion.Matches(actual)`. | None (Required) |
| `actual` | `ConcurrencyVersion` | Actual version discovered on the entity. | Non-negative 64-bit integer value. | None (Required) |
| `entityId` | `string` | Unique identifier of the entity. | Included in conflict metadata and diagnostics. | None (Required) |
| `entityType` | `string` | Type name of the entity. | Included in conflict metadata and metrics tags. | None (Required) |
| `conflict` | `ConcurrencyConflict?` | Output conflict descriptor (`[NotNullWhen(false)]`). | Populated when returning `false`; `null` when returning `true`. | Out parameter |

### 3. Returns
`bool` — `true` if `expected.Matches(actual)`; otherwise `false` with `conflict` populated and `ConcurrencyDiagnostics.RecordConflict` invoked.

### 4. Exceptions & Failure Contracts
- Guard exceptions: None on `CheckVersion`.
- Failure contract: Returns `false` and assigns `ConcurrencyConflict.VersionMismatch`.

### 5. Remarks
Stateless, thread-safe singleton (`OptimisticConcurrencyChecker.Instance`). Pair with `CheckToken<TToken>` for zero-boxing value-type token checks.

### 6. Basic Example
```csharp
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.Controllers;

bool valid = OptimisticConcurrencyChecker.Instance.CheckVersion(
    ExpectedVersion.Specific(2), ConcurrencyVersion.From(2), "ORD-1", "Order", out _);
```

### 7. Advanced Example
```csharp
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.Controllers;
using EricksonLopez.Concurrency.PostgreSql;

var expected = XminConcurrencyToken.From(100);
var actual = XminConcurrencyToken.From(101);
bool tokenValid = OptimisticConcurrencyChecker.Instance.CheckToken<XminConcurrencyToken>(
    expected, actual, "ORD-1", "Order", out ConcurrencyConflict? conflict);
```

### 8. Best Practices
- Use the generic `CheckToken<TToken>` overload for struct tokens (`ConcurrencyToken`, `XminConcurrencyToken`, `SqlServerRowVersionToken`, `OracleRowScnToken`) to avoid boxing.

### 9. Performance Profile
`O(1)` time, `0 B` heap allocation (`0.5336 ns` for `CheckVersion`; `22.8653 ns` and `64 B` boxing for polymorphic `CheckToken(IConcurrencyToken)` in `BenchmarkDotNet` `.NET 10.0.12` EPYC baseline) on the no-conflict path.

### 10. Common Errors
- Ignoring the `[NotNullWhen(false)]` `conflict` output parameter when `CheckVersion` returns `false`.

### 11. When to Use
Use in hot verification loops, minimal APIs, or domain guards where lock acquisition is unnecessary.

### 12. When NOT to Use
Do not use when concurrent in-memory mutations must be serialized per `entityId`; use `ConcurrencyController.ExecuteCasAsync` instead.

---

## `EricksonLopez.Concurrency.Controllers.ConcurrencyController.ExecuteCasAsync`

### 1. Signature
```csharp
public ValueTask<CasResult<TEntity>> ExecuteCasAsync<TEntity>(
    TEntity entity,
    ExpectedVersion expected,
    string entityId,
    Func<TEntity, CancellationToken, ValueTask<TEntity>> mutate,
    CancellationToken cancellationToken = default)
    where TEntity : class, IVersionedEntity
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `entity` | `TEntity` | Entity implementing `IVersionedEntity` (and optionally `IMutableVersionedEntity`). | Non-null (`ArgumentNullException`). | None (Required) |
| `expected` | `ExpectedVersion` | Expected version precondition prior to mutating. | Checked under per-`entityId` striped lock. | None (Required) |
| `entityId` | `string` | Unique key used for stripe lock partitioning and reentrancy tracking. | Non-null, non-whitespace (`ArgumentException`); non-reentrant within async flow. | None (Required) |
| `mutate` | `Func<TEntity, CancellationToken, ValueTask<TEntity>>` | Mutation delegate returning the updated entity. | Non-null (`ArgumentNullException`); must return non-null and advance `Version` if not `IMutableVersionedEntity`. | None (Required) |
| `cancellationToken` | `CancellationToken` | Cooperative caller cancellation token. | Preserved over `TimeoutException` when canceled. | `default` |

### 3. Returns
`ValueTask<CasResult<TEntity>>` — `CasResult.Succeeded(mutated, nextVersion)` or `CasResult.Conflicted(conflict)` (unless `ThrowOnUnresolvedConflict` is `true`).

### 4. Exceptions & Failure Contracts
- `ArgumentNullException` / `ArgumentException`: `entity`/`mutate` is `null` or `entityId` is null/whitespace.
- `ObjectDisposedException`: Controller has been disposed.
- `OperationCanceledException`: Caller `cancellationToken` canceled (strictly preserved over `TimeoutException` per `BC-014`).
- `TimeoutException`: `DefaultMaxAcquisitionTimeout` (10s default) or `DefaultMaxExecutionTimeout` (30s default) exceeded.
- `InvalidOperationException`: Reentrant call on same `entityId`, `mutate` returned `null`, or immutable entity failed to advance `Version`.
- `ConcurrencyException`: Thrown on conflict only when `ConcurrencyOptions.ThrowOnUnresolvedConflict == true`.

### 5. Remarks
Uses `System.Threading.Lock` stripe partitioning (`StripeCount >= 256`), bounded `RefCountedLock` pooling (`MaxPooledLocks = 4096`), and cooperative `_disposeCts` cancellation (`BC-013`). Does **not** roll back partial mutations if `mutate` throws; pass immutable records or deep clones.

### 6. Basic Example
```csharp
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.Controllers;

await using var controller = new ConcurrencyController();
```

### 7. Advanced Example
```csharp
using System;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.Controllers;
using EricksonLopez.Concurrency.DependencyInjection;

public sealed class LedgerEntry : IMutableVersionedEntity
{
    public string Id { get; init; } = string.Empty;
    public decimal Balance { get; set; }
    public long Version { get; set; } = 1;
}

public static async Task<CasResult<LedgerEntry>> ApplyAsync(LedgerEntry entry, CancellationToken ct)
{
    var options = new ConcurrencyOptions { MaxPooledLocks = 2048 };
    await using var controller = new ConcurrencyController(options);
    return await controller.ExecuteCasAsync(
        entry,
        ExpectedVersion.Specific(entry.Version),
        entry.Id,
        static (e, _) =>
        {
            e.Balance += 50m;
            return ValueTask.FromResult(e);
        },
        ct);
}
```

### 8. Best Practices
- Register `IConcurrencyController` as a Singleton via `AddEricksonLopezConcurrency()` and dispose cleanly on shutdown.
- Keep `mutate` delegates strictly in-memory and free of network I/O.

### 9. Performance Profile
`~374 ns`, `584 B` allocated per call (`ReentrancyNode` + linked `CancellationTokenSource`s); `SemaphoreSlim` locks are pooled up to `MaxPooledLocks`.

### 10. Common Errors
- Invoking `ExecuteCasAsync` recursively for the same `entityId` inside `mutate`, triggering `InvalidOperationException`.

### 11. When to Use
Use for thread-safe in-memory Compare-And-Swap state transitions on cached aggregates or process-local actors.

### 12. When NOT to Use
Do not use for cross-node distributed mutual exclusion (`EricksonLopez.DistributedLock`) or database persistence (`ConcurrencyDapperExtensions`).

---

## `EricksonLopez.Concurrency.DependencyInjection.ConcurrencyOptions`

### 1. Signature
```csharp
public sealed class ConcurrencyOptions
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `DefaultResolutionStrategy` | `ConflictResolutionStrategy` | Default arbitration strategy applied by DI-configured workflows. | Defined `ConflictResolutionStrategy` enum value. | `ConflictResolutionStrategy.Reject` |
| `EnableDiagnostics` | `bool` | Enables or disables `ActivitySource` spans and `Meter` metrics. | Boolean toggle. | `true` |
| `DefaultConflictClassification` | `ConcurrencyConflictClassification` | Default classification used when constructing diagnostics. | Defined enum value. | `ConcurrencyConflictClassification.Transient` |
| `RecordDetailedActivityTags` | `bool` | Controls emission of `concurrency.entity_id` tags on spans. | Disable for PII-sensitive entity IDs. | `true` |
| `ThrowOnUnresolvedConflict` | `bool` | Throws `ConcurrencyException` instead of returning `CasResult.Conflicted`. | Boolean toggle. | `false` |
| `DefaultMaxAcquisitionTimeout` | `TimeSpan` | Maximum wait for striped semaphore lock acquisition. | Must be `>= TimeSpan.Zero` or `Timeout.InfiniteTimeSpan` (`ConcurrencyConfigurationException`). | `TimeSpan.FromSeconds(10)` |
| `DefaultMaxExecutionTimeout` | `TimeSpan` | Maximum duration allowed for the `mutate` delegate. | Must be `>= TimeSpan.Zero` or `Timeout.InfiniteTimeSpan` (`ConcurrencyConfigurationException`). | `TimeSpan.FromSeconds(30)` |
| `StripeCount` | `int` | Partition count in striped lock array. | Read once when `ConcurrencyController` is constructed. | `CalculateDefaultStripeCount(Environment.ProcessorCount)` |
| `MaxPooledLocks` | `int` | Maximum idle `RefCountedLock` instances retained per controller. | Bounded capacity preventing unbounded memory growth. | `4096` |

### 3. Returns
Configured `ConcurrencyOptions` instance registered as singleton in `IServiceCollection`.

### 4. Exceptions & Failure Contracts
- `ConcurrencyConfigurationException`: Thrown by `ConcurrencyController` constructor if `DefaultMaxAcquisitionTimeout` or `DefaultMaxExecutionTimeout` is negative (and not `Timeout.InfiniteTimeSpan`).

### 5. Remarks
Validated eagerly when `ConcurrencyController` is constructed.

### 6. Basic Example
```csharp
using EricksonLopez.Concurrency.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();
services.AddEricksonLopezConcurrency(options => options.MaxPooledLocks = 4096);
```

### 7. Advanced Example
```csharp
using System;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();
services.AddEricksonLopezConcurrency(options =>
{
    options.DefaultResolutionStrategy = ConflictResolutionStrategy.Reject;
    options.EnableDiagnostics = true;
    options.RecordDetailedActivityTags = false;
    options.ThrowOnUnresolvedConflict = false;
    options.DefaultMaxAcquisitionTimeout = TimeSpan.FromSeconds(10);
    options.DefaultMaxExecutionTimeout = TimeSpan.FromSeconds(30);
    options.StripeCount = ConcurrencyOptions.CalculateDefaultStripeCount(Environment.ProcessorCount);
    options.MaxPooledLocks = 2048;
});
```

### 8. Best Practices
- Disable `RecordDetailedActivityTags` in PII-sensitive workloads if `entityId` contains personal identifiers.

### 9. Performance Profile
Singleton configuration object allocated once at application startup.

### 10. Common Errors
- Setting negative timeouts in configuration, causing `ConcurrencyConfigurationException` on controller instantiation.

### 11. When to Use
Use at composition root via `AddEricksonLopezConcurrency(Action<ConcurrencyOptions>)`.

### 12. When NOT to Use
Do not mutate `ConcurrencyOptions` after `ConcurrencyController` has been constructed; `StripeCount` and `MaxPooledLocks` are read at construction time.

---

## `EricksonLopez.Concurrency.Resolvers.RefreshAndRetryConflictResolver<TEntity>.ResolveAsync`

### 1. Signature
```csharp
public ValueTask<ConflictResolution<TEntity>> ResolveAsync(
    TEntity proposedEntity,
    TEntity? currentDatabaseEntity,
    ConcurrencyConflict conflict,
    CancellationToken cancellationToken = default)
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `proposedEntity` | `TEntity` | Locally modified entity that triggered the conflict. | Non-null (`ArgumentNullException`). | None (Required) |
| `currentDatabaseEntity` | `TEntity?` | Current persisted entity if already loaded. | If `null`, `refreshDelegate` reloads fresh state up to `MaxRetries` attempts. | None (Required) |
| `conflict` | `ConcurrencyConflict` | Structured conflict descriptor. | Non-null (`ArgumentNullException`); `NonRetryable`/`Fatal` rejected immediately. | None (Required) |
| `cancellationToken` | `CancellationToken` | Cooperative cancellation token. | Checked before/during reload attempts (`OperationCanceledException`). | `default` |

### 3. Returns
`ValueTask<ConflictResolution<TEntity>>` — `ConflictResolution.Rejected` for `NonRetryable`/`Fatal` or missing state; otherwise `ConflictResolution.RefreshedAndRetried`.

### 4. Exceptions & Failure Contracts
- `ArgumentNullException`: `proposedEntity` or `conflict` is `null`.
- `ArgumentOutOfRangeException`: Constructor throws if `maxRetries < 1`.
- `OperationCanceledException`: Propagated when `cancellationToken` is canceled.

### 5. Remarks
Supports optional `reapplyDelegate` and `RetryDelayProvider(attempt)` backoff function across both public constructors.

### 6. Basic Example
```csharp
using System.Threading.Tasks;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.Resolvers;

var resolver = new RefreshAndRetryConflictResolver<object>(
    (id, ct) => ValueTask.FromResult<object?>(new object()),
    maxRetries: 3);
```

### 7. Advanced Example
```csharp
using System;
using System.Threading.Tasks;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.Resolvers;

var resolver = new RefreshAndRetryConflictResolver<string>(
    refreshDelegate: (id, ct) => ValueTask.FromResult<string?>("fresh-state"),
    reapplyDelegate: (proposed, fresh) => $"{fresh}+{proposed}",
    maxRetries: 3,
    retryDelayProvider: attempt => TimeSpan.FromMilliseconds(25 * attempt));
```

### 8. Best Practices
- Supply a `reapplyDelegate` that merges commutative deltas rather than overwriting fields blindly.

### 9. Performance Profile
`O(MaxRetries)` asynchronous reload calls; zero extra allocations when `currentDatabaseEntity` is already available.

### 10. Common Errors
- Returning `null` from `refreshDelegate` permanently, exhausting `MaxRetries` and returning `Rejected`.

### 11. When to Use
Use when stale state conflicts can be deterministically reconciled by reloading fresh state.

### 12. When NOT to Use
Do not use for `NonRetryable` or `Fatal` conflicts (`StateDeleted`); the resolver immediately rejects them.

---

## `EricksonLopez.Concurrency.Dapper.ConcurrencyDapperExtensions.ExecuteOptimisticAsync`

### 1. Signature
```csharp
public static Task<ConcurrencyConflict?> ExecuteOptimisticAsync(
    this IDbConnection connection,
    string sql,
    object? param,
    ExpectedVersion expectedVersion,
    string entityId,
    string entityType,
    IDbTransaction? transaction = null,
    int? commandTimeout = null,
    CommandType? commandType = null,
    CancellationToken cancellationToken = default)
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `connection` | `IDbConnection` | Database connection used to execute the update. | Non-null (`ArgumentNullException`). | None (Required) |
| `sql` | `string` | Parameterized SQL statement containing optimistic `WHERE` predicates. | Non-null, non-whitespace (`ArgumentException`). | None (Required) |
| `param` | `object?` | Dapper parameter object or `DynamicParameters`. | Bound to SQL command via Dapper. | None (Required) |
| `expectedVersion` | `ExpectedVersion` | Constrained version precondition (`Specific`, `New`, or `Exists`). | `ExpectedVersion.Any` is forbidden (`ArgumentException`). | None (Required) |
| `entityId` | `string` | Entity identifier recorded in conflict diagnostics. | Forwarded to `ConcurrencyConflict.VersionMismatch` when 0 rows affected. | None (Required) |
| `entityType` | `string` | Entity type name recorded in conflict diagnostics. | Forwarded to `ConcurrencyConflict.VersionMismatch` when 0 rows affected. | None (Required) |
| `transaction` | `IDbTransaction?` | Optional active database transaction. | Passed to `CommandDefinition`. | `null` |
| `commandTimeout` | `int?` | Optional command timeout in seconds. | Passed to `CommandDefinition`. | `null` |
| `commandType` | `CommandType?` | Optional ADO.NET `CommandType`. | Passed to `CommandDefinition`. | `null` |
| `cancellationToken` | `CancellationToken` | Cooperative cancellation token. | Propagated to Dapper `ExecuteAsync`. | `default` |

### 3. Returns
`Task<ConcurrencyConflict?>` — `null` when `rowsAffected == 1`; `ConcurrencyConflict.VersionMismatch` when `rowsAffected == 0`.

### 4. Exceptions & Failure Contracts
- `ArgumentNullException` / `ArgumentException`: `connection` is `null`, `sql` is whitespace, or `expectedVersion.Kind == ExpectedVersionKind.Any` (`BC-017`).
- `InvalidOperationException`: Thrown when `rowsAffected != 0 && rowsAffected != 1` (catches `SET NOCOUNT ON` negative row counts or missing primary key predicates).

### 5. Remarks
Executes a single-roundtrip conditional SQL update with zero preceding `SELECT` queries. Uses `Dapper 2.1.x` (`CommandDefinition`), which is not Native AOT compatible.

### 6. Basic Example
```csharp
using System.Data;
using System.Threading.Tasks;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.Dapper;

public static Task<ConcurrencyConflict?> UpdateAsync(IDbConnection db, string sql, string id, long expected) =>
    db.ExecuteOptimisticAsync(sql, new { Id = id, ExpectedVersion = expected }, ExpectedVersion.Specific(expected), id, "Order");
```

### 7. Advanced Example
```csharp
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.Dapper;
using EricksonLopez.Concurrency.Result;
using EricksonLopez.Result;

public static async Task<Result> SaveOrderAsync(
    IDbConnection db,
    IDbTransaction tx,
    string orderId,
    string tenantId,
    ExpectedVersion expected,
    CancellationToken ct)
{
    string sql = OptimisticUpdateBuilder.BuildVersionedUpdate(
        tableName: "orders",
        setClauses: "status = @Status",
        tenantColumn: "tenant_id",
        tenantParam: "TenantId");

    ConcurrencyConflict? conflict = await db.ExecuteOptimisticAsync(
        sql,
        new { Id = orderId, TenantId = tenantId, Status = "Paid", ExpectedVersion = (long)expected.Version },
        expected,
        orderId,
        "Order",
        transaction: tx,
        cancellationToken: ct);

    return conflict.ToResult();
}
```

### 8. Best Practices
- Pair with `OptimisticUpdateBuilder.BuildVersionedUpdate` and keep `SET NOCOUNT OFF` on SQL Server connections.

### 9. Performance Profile
Single database roundtrip; zero extra `SELECT` queries.

### 10. Common Errors
- Passing `ExpectedVersion.Any` or executing updates affecting `> 1` row.

### 11. When to Use
Use for all optimistic conditional relational updates executed through Dapper.

### 12. When NOT to Use
Do not use in `<PublishAot>true</PublishAot>` binaries (`Dapper 2.1.x` uses `Reflection.Emit`); use `RowVersionTypeHandler` with raw ADO.NET commands instead.

---

## `EricksonLopez.Concurrency.Result.ConcurrencyResultExtensions.FromRowsAffected`

### 1. Signature
```csharp
public static Result FromRowsAffected(int rowsAffected, string entityId, string entityType, ExpectedVersion expectedVersion)
public static Result<TEntity> FromRowsAffected<TEntity>(int rowsAffected, TEntity entity, string entityId, ExpectedVersion expectedVersion) where TEntity : class
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `rowsAffected` | `int` | Row count returned by `ExecuteNonQueryAsync`. | Must be `1` (success) or `0` (conflict); `< 0` or `> 1` throws `InvalidOperationException`. | None (Required) |
| `entity` | `TEntity` | Updated entity returned on `Result<TEntity>.Success` (typed overload). | Non-null (`ArgumentNullException`). | None (Required) |
| `entityId` | `string` | Unique entity identifier for conflict construction. | Recorded on `ConcurrencyConflict`. | None (Required) |
| `entityType` | `string` | Entity type discriminator (`string` overload only). | Recorded on `ConcurrencyConflict`. | None (Required) |
| `expectedVersion` | `ExpectedVersion` | Expected version precondition. | Recorded on `ConcurrencyConflict.VersionMismatch`. | None (Required) |

### 3. Returns
`EricksonLopez.Result.Result` or `Result<TEntity>` — Success when `rowsAffected == 1`; conflict failure (`Concurrency.VersionMismatch`) when `rowsAffected == 0`.

### 4. Exceptions & Failure Contracts
- `ArgumentNullException`: `entity` is `null`.
- `InvalidOperationException`: `rowsAffected < 0` (e.g., SQL Server `SET NOCOUNT ON`) or `rowsAffected > 1` (`BC-016`).

### 5. Remarks
Mirrors `ExecuteOptimisticAsync` strict single-row semantics for raw ADO.NET (`NpgsqlCommand`, `SqlCommand`) callers. Native AOT safe.

### 6. Basic Example
```csharp
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.Result;
using EricksonLopez.Result;

Result r = ConcurrencyResultExtensions.FromRowsAffected(1, "ACC-1", "BankAccount", ExpectedVersion.Specific(1));
```

### 7. Advanced Example
```csharp
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.Result;
using EricksonLopez.Result;

var order = new object();
Result<object> res = ConcurrencyResultExtensions.FromRowsAffected(0, order, "ORD-1", ExpectedVersion.Specific(2));
```

### 8. Best Practices
- Ensure SQL `UPDATE` predicates target a unique primary key + version column.

### 9. Performance Profile
`0 B` heap allocation on `rowsAffected == 1`.

### 10. Common Errors
- Leaving `SET NOCOUNT ON` active in SQL Server stored procedures (`rowsAffected == -1` throws `InvalidOperationException`).

### 11. When to Use
Use when mapping raw ADO.NET `ExecuteNonQueryAsync()` counts directly into `EricksonLopez.Result`.

### 12. When NOT to Use
Do not use for multi-row batch updates (`UPDATE ... WHERE tenant_id = @TenantId`).

---

## `EricksonLopez.Concurrency.AspNetCore.Extensions.ConcurrencyHttpExtensions.SetConcurrencyETag`

### 1. Signature
```csharp
public static void SetConcurrencyETag(this HttpResponse response, IConcurrencyToken token, bool isWeak = true)
public static void SetConcurrencyETag(this HttpResponse response, ConcurrencyToken token, bool isWeak = true)
public static void SetConcurrencyETag(this HttpResponse response, ConcurrencyVersion version, bool isWeak = true)
public static void SetConcurrencyETag(this HttpResponse response, long version, bool isWeak = true)
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `response` | `HttpResponse` | Outgoing ASP.NET Core HTTP response. | Non-null (`ArgumentNullException`). | None (Required) |
| `token` / `version` | `IConcurrencyToken` / `ConcurrencyToken` / `ConcurrencyVersion` / `long` | Concurrency validator formatted into the HTTP `ETag` header. | Must not contain control chars (`< 0x20`, `0x7F`, CR/LF) or `"` (`ArgumentException`). | None (Required) |
| `isWeak` | `bool` | Emits weak (`W/"..."`) vs strong (`"..."`) RFC 9110 validator. | Boolean flag. | `true` |

### 3. Returns
`void` — Writes validated `HeaderNames.ETag` header onto `response.Headers`.

### 4. Exceptions & Failure Contracts
- `ArgumentNullException`: `response` or `IConcurrencyToken` is `null`.
- `ArgumentException`: Token contains control characters (`< 0x20`, `0x7F`, CR/LF) or unescaped `"` (`BC-018`).

### 5. Remarks
Pairs with `HttpRequest.GetExpectedConcurrencyVersion` (which also maps `If-Match: *` -> `ExpectedVersion.Exists` and `If-None-Match: *` -> `ExpectedVersion.New`) and `ConcurrencyProblemDetailsJsonContext` for Native AOT HTTP 409 responses.

### 6. Basic Example
```csharp
using EricksonLopez.Concurrency.AspNetCore.Extensions;
using Microsoft.AspNetCore.Http;

var ctx = new DefaultHttpContext();
ctx.Response.SetConcurrencyETag(5L, isWeak: true);
```

### 7. Advanced Example
```csharp
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.AspNetCore.Extensions;
using Microsoft.AspNetCore.Http;

var ctx = new DefaultHttpContext();
ctx.Request.Headers.IfMatch = "*";
ExpectedVersion? precondition = ctx.Request.GetExpectedConcurrencyVersion();
ctx.Response.SetConcurrencyETag(ConcurrencyToken.NewGuid(), isWeak: false);
```

### 8. Best Practices
- Prefer the `ConcurrencyToken` value-struct overload over `IConcurrencyToken` to avoid heap boxing.

### 9. Performance Profile
`O(n)` ASCII control-character scan over token string; zero reflection.

### 10. Common Errors
- Passing unvalidated user-supplied strings containing `"` or `\r\n` into `SetConcurrencyETag`.

### 11. When to Use
Use on ASP.NET Core `GET`, `PUT`, `PATCH`, and `409 Conflict` responses to advertise current entity validators.

### 12. When NOT to Use
Do not use outside HTTP boundaries; domain entities store `ConcurrencyVersion` or `IConcurrencyToken`.

---

## `EricksonLopez.Concurrency.Mediator.ConcurrencyBehavior<TRequest, TResponse>.Handle`

### 1. Signature
```csharp
public ValueTask<TResponse> Handle<TNext>(
    TRequest request,
    TNext next,
    CancellationToken cancellationToken)
    where TNext : struct, INext<TResponse>
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `request` | `TRequest` | Dispatched Mediator request. | Non-null (`ArgumentNullException`); instrumented when implementing `IConcurrencyAwareRequest`. | None (Required) |
| `next` | `TNext` | Next continuation in the Mediator pipeline. | Constrained `struct` (`where TNext : struct, INext<TResponse>`) avoiding closure boxing. | None (Required) |
| `cancellationToken` | `CancellationToken` | Cooperative cancellation token. | Checked via `ThrowIfCancellationRequested()`. | None (Required) |

### 3. Returns
`ValueTask<TResponse>` — Downstream response; emits `concurrency.mediator.handle` OpenTelemetry spans and duration/conflict metrics when `request is IConcurrencyAwareRequest`.

### 4. Exceptions & Failure Contracts
- `ArgumentNullException`: `request` is `null`.
- `OperationCanceledException`: `cancellationToken` canceled.
- `ConcurrencyException`: Caught solely to record span status/conflict counter, then rethrown.

### 5. Remarks
Strictly observability-only (`ADR-005`): handlers remain responsible for enforcing `IConcurrencyController` checks. Under Native AOT with value-type responses (`Result<T>`), register with `AddConcurrencyMediatorBehavior<TRequest, TResponse>()`.

### 6. Basic Example
```csharp
using EricksonLopez.Concurrency.Mediator.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();
services.AddConcurrencyMediatorBehavior();
```

### 7. Advanced Example
```csharp
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.Mediator;
using EricksonLopez.Mediator;
using EricksonLopez.Result;
using Microsoft.Extensions.DependencyInjection;

public sealed record AdjustBalanceCommand(string Id, ExpectedVersion Expected)
    : IRequest<Result<bool>>, IConcurrencyAwareRequest
{
    ExpectedVersion? IConcurrencyAwareRequest.ExpectedVersion => Expected;
}

public static void RegisterAot(IServiceCollection services) =>
    services.AddConcurrencyMediatorBehavior<AdjustBalanceCommand, Result<bool>>();
```

### 8. Best Practices
- Use the closed-generic `AddConcurrencyMediatorBehavior<TRequest, TResponse>()` overload for Native AOT apps returning `Result<T>`.

### 9. Performance Profile
Zero-overhead pass-through when `request` does not implement `IConcurrencyAwareRequest` or `EnableDiagnostics == false`.

### 10. Common Errors
- Assuming `ConcurrencyBehavior` enforces optimistic version checks automatically against the database; it only instruments telemetry.

### 11. When to Use
Use to trace and meter CQRS commands implementing `IConcurrencyAwareRequest`.

### 12. When NOT to Use
Do not rely on it as a substitute for `ExecuteOptimisticAsync` or `IConcurrencyController.VerifyVersion`.

---

## `EricksonLopez.Concurrency.PostgreSql.RowVersionTypeHandler.ParseXminToken`

### 1. Signature
```csharp
public static void SetParameterValue(IDbDataParameter parameter, uint value)
public static void SetParameterValue(IDbDataParameter parameter, XminConcurrencyToken token)
public static uint ParseUInt32(object value)
public static XminConcurrencyToken ParseXminToken(object value)
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `parameter` | `IDbDataParameter` | ADO.NET parameter receiving the `xmin` value. | Non-null (`ArgumentNullException`); sets `DbType = DbType.Int64`. | None (Required) |
| `value` | `uint` / `object` | Unsigned 32-bit `xmin` value or boxed scalar from database reader. | Non-null (`ArgumentNullException`), non-`DBNull` (`InvalidCastException`), integer in `[0, uint.MaxValue]` (`OverflowException`/`FormatException`). | None (Required) |
| `token` | `XminConcurrencyToken` | PostgreSQL `xmin` concurrency token. | Value struct wrapping `uint Xmin`. | None (Required) |

### 3. Returns
`XminConcurrencyToken` / `uint` — Overflow-checked 32-bit unsigned row version (`xmin`).

### 4. Exceptions & Failure Contracts
- `ArgumentNullException`: `parameter` or `value` is `null`.
- `InvalidCastException`: `value` is `DBNull`.
- `OverflowException`: Numeric value `< 0` or `> uint.MaxValue`.
- `FormatException`: Fractional `decimal`/`double`/`float` or invalid numeric string.

### 5. Remarks
Prevents Npgsql rejection of `DbType.UInt32` by binding as `DbType.Int64`. Pairs with `UInt32BigIntTypeHandler` for Dapper and dialect classifiers/lock extensions (`PostgreSqlConcurrencyErrorClassifier`, `SqlServerErrorClassifier`, `MySqlConcurrencyErrorClassifier`, `MariaDbConcurrencyErrorClassifier`, `OracleConcurrencyErrorClassifier`, `SqliteConcurrencyErrorClassifier`).

### 6. Basic Example
```csharp
using EricksonLopez.Concurrency.PostgreSql;
using Npgsql;

var param = new NpgsqlParameter { ParameterName = "@ExpectedXmin" };
RowVersionTypeHandler.SetParameterValue(param, 12345u);
XminConcurrencyToken token = RowVersionTypeHandler.ParseXminToken(param.Value!);
```

### 7. Advanced Example
```csharp
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.PostgreSql;
using Npgsql;

var param = new NpgsqlParameter { ParameterName = "@ExpectedXmin" };
var expected = XminConcurrencyToken.From(987654321u);
RowVersionTypeHandler.SetParameterValue(param, expected);
uint raw = RowVersionTypeHandler.ParseUInt32(param.Value!);
string sql = "SELECT id, xmin FROM accounts WHERE id = @Id".WithLock(PostgreSqlLockMode.ForUpdateNoWait);
```

### 8. Best Practices
- Always bind `xmin` via `RowVersionTypeHandler` (raw ADO.NET) or `AddEricksonLopezConcurrencyDapper()` (Dapper `UInt32BigIntTypeHandler`).

### 9. Performance Profile
`O(1)` checked arithmetic conversion with zero reflection.

### 10. Common Errors
- Passing `DBNull.Value` directly without null-guarding nullable columns.

### 11. When to Use
Use with PostgreSQL `xmin` or `uint` row-version columns across Npgsql / ADO.NET commands.

### 12. When NOT to Use
Do not use for 64-bit `ConcurrencyVersion` (`BIGINT`) or SQL Server 8-byte `SqlServerRowVersionToken`.

---

## `EricksonLopez.Concurrency.Testing.FakeConcurrencyController.WithConflictOnNextWrite`

### 1. Signature
```csharp
public FakeConcurrencyController WithConflictOnNextWrite(ConcurrencyConflict conflict)
public FakeConcurrencyController WithConflictOnNextWrite(
    ConcurrencyConflictType type,
    string? entityId = null,
    string? entityType = null,
    ConcurrencyConflictClassification classification = ConcurrencyConflictClassification.Transient)
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `conflict` | `ConcurrencyConflict` | Explicit conflict descriptor queued for the next invocation. | Non-null (`ArgumentNullException`). | None (Required) |
| `type` | `ConcurrencyConflictType` | Conflict category for synthesized conflict. | Defined enum member. | None (Required) |
| `entityId` | `string?` | Optional entity identifier for synthesized conflict. | Falls back to `"test-entity-id"` when `null`. | `null` |
| `entityType` | `string?` | Optional entity type name for synthesized conflict. | Falls back to `"TestEntity"` when `null`. | `null` |
| `classification` | `ConcurrencyConflictClassification` | Operational classification assigned to synthesized conflict. | Defined enum member. | `ConcurrencyConflictClassification.Transient` |

### 3. Returns
`FakeConcurrencyController` — Fluent self-reference (`this`) for test fixture chaining.

### 4. Exceptions & Failure Contracts
- `ArgumentNullException`: `conflict` is `null`.
- Enforces Liskov parity with `ConcurrencyController`: `VerifyVersion`/`VerifyToken`/`ExecuteCasAsync` throw `ArgumentException` on whitespace `entityId`, and `ExecuteCasAsync` throws `InvalidOperationException` if `mutate` returns `null` (`BC-019`).

### 5. Remarks
Thread-safe mock-free test double using `System.Threading.Lock` and `ConcurrentQueue`, recording `VerifyVersionInvocations`, `VerifyTokenInvocations`, and `ExecuteCasInvocations`.

### 6. Basic Example
```csharp
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.Testing;

var fake = new FakeConcurrencyController()
    .WithConflictOnNextWrite(ConcurrencyConflictType.VersionMismatch, "ACC-1", "BankAccount");
```

### 7. Advanced Example
```csharp
using System.Threading.Tasks;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.Testing;

var conflict = new ConcurrencyConflictBuilder()
    .WithEntityId("ACC-1")
    .WithEntityType("BankAccount")
    .WithConflictType(ConcurrencyConflictType.VersionMismatch)
    .WithVersions(ExpectedVersion.Specific(1), ActualVersion.From(2))
    .Build();

var fake = new FakeConcurrencyController()
    .WithConflictOnNextWrite(conflict)
    .WithSuccessOnNextWrite(nextVersion: 3);
```

### 8. Best Practices
- Call `fake.Reset()` between tests if sharing a fixture instance.

### 9. Performance Profile
In-memory `ConcurrentQueue` + `Lock`; zero dynamic proxy generation or reflection overhead.

### 10. Common Errors
- Using permanent `WithConflict(...)` when testing single-retry recovery instead of queue-based `WithConflictOnNextWrite(...)`.

### 11. When to Use
Use in unit tests for command handlers, services, and retry orchestrators depending on `IConcurrencyController`.

### 12. When NOT to Use
Never register `FakeConcurrencyController` in production DI containers; use `ConcurrencyController`.

---

## Complete Package Catalog & Remaining Public Types (`83 / 83` Public Types)

The sections above detail the primary high-frequency APIs in full 12-part Microsoft Learn depth. For completeness against `docs/showcase/api-inventory.md`, every remaining public type across all **13 NuGet packages** (`83` total public types) is summarized below.

### `EricksonLopez.Concurrency.Abstractions` (19 Remaining Types)
| Type | Kind | Key Contracts / Members | Responsibility & Invariants |
|---|---|---|---|
| `ConcurrencyVersion<TEntity>` | `readonly record struct` | `None`, `Initial`, `Value`, `IsNone`, `ToUntyped()`, `Next()`, `ISpanParsable<T>` / `ISpanFormattable` | Strongly-typed phantom-entity monotonic version preventing cross-aggregate version swaps. |
| `ActualVersion` | `readonly record struct` | `NotFound`, `Version`, `Exists`, `From(long)`, `From(ConcurrencyVersion)` | Observed storage version (distinguishes absent row from version `0`). |
| `CasResult<TEntity>` / `CasResult` | `readonly record struct` / `static class` | `IsSuccess`, `IsConflict`, `IsInitialized`, `Entity`, `NewVersion`, `Conflict`, `Succeeded<T>`, `Conflicted<T>` | Explicit Compare-And-Swap outcome value avoiding exception-driven control flow. |
| `ConflictResolution<TEntity>` / `ConflictResolution` | `readonly record struct` / `static class` | `ResolvedEntity`, `Strategy`, `IsResolved`, `Reason`, `Rejected<T>`, `Merged<T>`, `LastWriteWins<T>`, `RefreshedAndRetried<T>` | Outcome produced by `IConcurrencyConflictResolver<TEntity>`. |
| `ConcurrencyConflictClassification` / `ConcurrencyConflictType` / `ConflictResolutionStrategy` / `ExpectedVersionKind` | `enum : byte` | Closed discriminators (`Transient`, `Retryable`, `NonRetryable`, `StaleState`, `Fatal`; `VersionMismatch`, `TokenMismatch`, `StateDeleted`, `SerializationFailure`, `Deadlock`, `LockUnavailable`, `AlreadyExists`, `Custom`) | Explicit conflict taxonomy, resolution actions, and version preconditions. |
| `IConcurrencyAware` / `IVersionedEntity` / `IVersionedEntity<TEntity>` / `IMutableVersionedEntity` | `interface` | `ConcurrencyToken`, `Version`, `TypedVersion` | Domain entity contracts exposing optimistic tokens or monotonic versions (`IMutableVersionedEntity` allows controller auto-increment). |
| `IConcurrencyChecker` / `IConcurrencyController` / `IConcurrencyConflictResolver<TEntity>` / `IConcurrencyToken` | `interface` | `CheckVersion`, `CheckToken`, `VerifyVersion`, `VerifyToken`, `ExecuteCasAsync`, `ResolveAsync`, `Value`, `TokenKind`, `IsEmpty` | Decoupled L0 verification, CAS, token, and reconciliation contracts. |
| `ConcurrencyException` / `ConcurrencyConfigurationException` / `ConcurrencyTokenMismatchException` | `class` | `Conflict`, `ExpectedToken`, `ActualToken` | Explicit domain/configuration failure exceptions thrown only on guard violations or `ThrowOnUnresolvedConflict == true`. |

### `EricksonLopez.Concurrency` Core (Remaining Types)
- **`ConcurrencyServiceCollectionExtensions`**: `AddEricksonLopezConcurrency(this IServiceCollection, Action<ConcurrencyOptions>? = null)` and `AddConflictResolver<TEntity, TResolver>(this IServiceCollection)`.
- **`ConcurrencyDiagnostics`**: `SourceName` (`"EricksonLopez.Concurrency"`), `Version` (`"3.0.0"`), `ActivitySource`, `Meter`, `ConflictsCounter` (`"concurrency.conflicts"`), `SuccessesCounter` (`"concurrency.successes"`), `FailuresCounter` (`"concurrency.failures"`, reserved in v3.0.0), `MergesCounter` (`"concurrency.merges"`), `OperationDurationHistogram` (`"concurrency.duration"`), `StartActivity`, `RecordConflict`, `RecordSuccess`, `RecordMerge`.
- **`RejectConflictResolver<TEntity>`**, **`LastWriteWinsConflictResolver<TEntity>`**, **`DelegateConflictResolver<TEntity>`**: Built-in `IConcurrencyConflictResolver<TEntity>` implementations supporting strict rejection, explicit last-write-wins (`synchronizeVersionFromActual`, `rejectNonRetryable`), and custom domain merges.

### Satellite Packages (`AspNetCore`, `Dapper`, `Mediator`, `Result`, `Testing`)
- **AspNetCore (8)**: `ConcurrencyAspNetCoreServiceCollectionExtensions.AddConcurrencyAspNetCore()`, `ConcurrencyConflictHttpResult`, `ConcurrencyConflictMiddleware`, `ConcurrencyMiddlewareExtensions.UseConcurrencyConflictHandling()`, `ConcurrencyHttpExtensions` (`GetExpectedConcurrencyToken`, `GetExpectedConcurrencyVersion`, `SetConcurrencyETag`), `ConcurrencyResultExtensions.ConcurrencyConflict()`, `ConcurrencyProblemDetails`, `ConcurrencyProblemDetailsJsonContext` (AOT source-generated JSON context).
- **Dapper (4)**: `DapperConcurrencyServiceCollectionExtensions.AddEricksonLopezConcurrencyDapper()`, `ConcurrencyDapperExtensions` (`ExecuteOptimisticAsync`, `ExecuteOptimisticTokenAsync`), `OptimisticUpdateBuilder.BuildVersionedUpdate(...)`, `UInt32BigIntTypeHandler`.
- **Mediator (4)**: `ConcurrencyMediatorServiceCollectionExtensions` (`AddConcurrencyMediatorBehavior()`, `AddConcurrencyMediatorBehavior<TRequest, TResponse>()`), `ConcurrencyBehavior<TRequest, TResponse>`, `IConcurrencyAwareRequest`, `IConcurrencyAwareRequest<TResponse>`.
- **Result (2)**: `ConcurrencyErrors` (`ConcurrencyConflictCode`, `VersionMismatchCode`, `TokenMismatchCode`, `EntityDeletedCode`, `SerializationFailureCode`, `DeadlockCode`, `LockUnavailableCode`, `AlreadyExistsCode`, `FromConflict`, `VersionMismatch`, `TokenMismatch`), `ConcurrencyResultExtensions` (`ToResult<T>(CasResult<T>)`, `ToResult(ConcurrencyConflict?)`, `ToResult<T>(ConflictResolution<T>)`, `FromRowsAffected`).
- **Testing (5)**: `FakeConcurrencyController`, `ConcurrencyConflictBuilder`, `ExecuteCasInvocation`, `VerifyTokenInvocation`, `VerifyVersionInvocation`.

### Database Dialect Packages (`PostgreSql`, `SqlServer`, `Oracle`, `MySql`, `MariaDb`, `Sqlite`)
- **PostgreSql (6)**: `PostgreSqlConcurrencyServiceCollectionExtensions.AddEricksonLopezConcurrencyPostgreSql()`, `PostgreSqlConcurrencyErrorClassifier` (`40001`, `40P01`, `55P03`, `23505`), `PostgreSqlLockExtensions`, `PostgreSqlLockMode`, `RowVersionTypeHandler`, `XminConcurrencyToken` (`TokenKind = "PostgreSql.xmin"`).
- **SqlServer (5)**: `SqlServerConcurrencyServiceCollectionExtensions.AddEricksonLopezConcurrencySqlServer()`, `SqlServerErrorClassifier` (`1205`, `3960`/`3961`, `1222`, `2601`/`2627`), `SqlServerLockExtensions`, `SqlServerLockMode`, `SqlServerRowVersionToken` (`readonly struct`, `TokenKind = "SqlServer.RowVersion"`).
- **Oracle (5)**: `OracleConcurrencyServiceCollectionExtensions.AddEricksonLopezConcurrencyOracle()`, `OracleConcurrencyErrorClassifier` (`ORA-00060`, `ORA-00054`, `ORA-30006`, `ORA-08177`, `ORA-00001`), `OracleLockExtensions`, `OracleLockMode`, `OracleRowScnToken` (`TokenKind = "Oracle.ORA_ROWSCN"`).
- **MySql (4)**: `MySqlConcurrencyServiceCollectionExtensions.AddEricksonLopezConcurrencyMySql()`, `MySqlConcurrencyErrorClassifier` (`1213`, `1205`, `3572`, `1062`), `MySqlLockExtensions`, `MySqlLockMode`.
- **MariaDb (4)**: `MariaDbConcurrencyServiceCollectionExtensions.AddEricksonLopezConcurrencyMariaDb()`, `MariaDbConcurrencyErrorClassifier` (`1213`, `1205`, `3572`, `1062`), `MariaDbLockExtensions`, `MariaDbLockMode`.
- **Sqlite (2)**: `SqliteConcurrencyServiceCollectionExtensions.AddEricksonLopezConcurrencySqlite()`, `SqliteConcurrencyErrorClassifier` (`5`, `6`, `19`/`1555`/`2067`/`2579`).
