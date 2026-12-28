# Dapper Integration & Optimistic Updates

## 1. Zero-Roundtrip Optimistic Execution

`EricksonLopez.Concurrency.Dapper` provides asynchronous extension methods on `IDbConnection` that perform conditional optimistic updates and evaluate the rows affected count without performing extra round-trip queries.

```csharp
public static async Task<ConcurrencyConflict?> ExecuteOptimisticAsync(
    this IDbConnection connection,
    string sql,
    object? param,
    ExpectedVersion expectedVersion,
    string entityId,
    string entityType,
    IDbTransaction? transaction = null,
    int? commandTimeout = null,
    CommandType? commandType = null,
    CancellationToken cancellationToken = default);
```

> **Operational Guardrails**:
> - **Row-Count Disambiguation (`rowsAffected == 0`)**: A zero-row update indicates that the predicate `WHERE id = @Id [AND tenant_id = @TenantId] AND version = @ExpectedVersion` matched zero rows (which may represent a stale version, a missing/deleted row, or a tenant/RLS filter mismatch).
> - **SQL Server `SET NOCOUNT OFF` Requirement**: Ensure `SET NOCOUNT OFF` is active; under `SET NOCOUNT ON`, ADO.NET returns `-1` even when `1` row was updated, causing `ExecuteOptimisticAsync` to throw `InvalidOperationException`.
> - **SQL Injection Boundary in `OptimisticUpdateBuilder`**: `tableName` and column/parameter identifiers are validated, whereas `setClauses` is concatenated as a SQL assignment fragment and **must** use parameterized placeholders (`"status = @Status"`), never interpolated user values.
> - **Global `SqlMapper` Registration**: `services.AddEricksonLopezConcurrencyDapper()` registers `UInt32BigIntTypeHandler.Instance` globally in `Dapper.SqlMapper` so `uint` values (such as PostgreSQL `xmin`) bind cleanly as `DbType.Int64`.

```mermaid
sequenceDiagram
    participant Repo as Dapper Repository
    participant DB as PostgreSQL Database

    Repo->>DB: UPDATE orders SET status = @Status, version = version + 1 WHERE id = @Id AND version = @ExpectedVersion
    alt 1 Row Affected
        DB-->>Repo: 1
        Repo-->>Repo: Return null (Success)
    else 0 Rows Affected
        DB-->>Repo: 0
        Repo-->>Repo: Return ConcurrencyConflict.VersionMismatch
    end
```

---

## 2. OptimisticUpdateBuilder

`OptimisticUpdateBuilder` generates standardized, injection-safe parameterized SQL statements for versioned updates:

```csharp
string sql = OptimisticUpdateBuilder.BuildVersionedUpdate(
    tableName: "orders",
    setClauses: "status = @Status, total = @Total",
    idColumn: "id",
    versionColumn: "version",
    tenantColumn: "tenant_id");

// Generated SQL:
// UPDATE orders SET status = @Status, total = @Total, version = version + 1 
// WHERE id = @Id AND tenant_id = @TenantId AND version = @ExpectedVersion;
```

---

## 3. End-to-End Repository Pattern

```csharp
public sealed class OrderRepository : IOrderRepository
{
    private readonly IDbConnection _connection;

    public OrderRepository(IDbConnection connection)
    {
        _connection = connection;
    }

    public async Task<Result<Order>> UpdateOrderAsync(Order order, ExpectedVersion expectedVersion, CancellationToken ct)
    {
        string sql = OptimisticUpdateBuilder.BuildVersionedUpdate(
            tableName: "orders",
            setClauses: "total = @Total, updated_at = @UpdatedAt",
            idColumn: "id",
            versionColumn: "version");

        ConcurrencyConflict? conflict = await _connection.ExecuteOptimisticAsync(
            sql: sql,
            param: new { order.Id, order.Total, UpdatedAt = DateTimeOffset.UtcNow, ExpectedVersion = (long)expectedVersion.Version },
            expectedVersion: expectedVersion,
            entityId: order.Id,
            entityType: nameof(Order),
            cancellationToken: ct);

        if (conflict is not null)
        {
            return Result<Order>.Failure(ConcurrencyErrors.FromConflict(conflict));
        }

        order.Version++;
        return Result<Order>.Success(order);
    }
}
```
