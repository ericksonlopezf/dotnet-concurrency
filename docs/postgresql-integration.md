# PostgreSQL Integration & SQLSTATE Classification

## 1. PostgreSQL Concurrency Error Classifier

`PostgreSqlConcurrencyErrorClassifier` classifies PostgreSQL-specific exceptions (`Npgsql.PostgresException`) into structured `ConcurrencyConflict` records based on standard PostgreSQL SQLSTATE error codes:

| SQLSTATE Code | Name | Classification | Meaning |
|---|---|---|---|
| `40001` | `serialization_failure` | `Transient` (Retryable) | Concurrent transaction committed conflicting write under `SERIALIZABLE` or `REPEATABLE READ`. |
| `40P01` | `deadlock_detected` | `Transient` (Retryable) | PostgreSQL killed one transaction to resolve mutual dependency cycle. |
| `55P03` | `lock_not_available` | `NonRetryable` | `NOWAIT` lock failed to obtain row lock immediately. |
| `23505` | `unique_violation` | `NonRetryable` | Concurrent insert created a duplicate key or token. |

```csharp
try
{
    await repository.SaveAsync(entity, ct);
}
catch (PostgresException pgEx)
{
    ConcurrencyConflict? conflict = PostgreSqlConcurrencyErrorClassifier.ToConcurrencyConflict(pgEx, entity.Id, nameof(MyEntity));
    if (conflict is not null)
    {
        return Result.Failure(ConcurrencyErrors.FromConflict(conflict));
    }

    throw;
}
```

---

## 2. PostgreSQL `xmin` System Column Integration

PostgreSQL maintains an internal `xmin` system column containing the 32-bit transaction ID (XID) that inserted or updated each row. When binding `uint` `xmin` parameters through Dapper and Npgsql, call `services.AddEricksonLopezConcurrencyDapper()` at startup to register `UInt32BigIntTypeHandler` (which maps `uint` to `DbType.Int64`, avoiding Npgsql `DbType.UInt32` `NotSupportedException`) and use `WHERE id = @Id AND xmin::text::bigint = @ExpectedXmin`, or use `RowVersionTypeHandler` for direct `NpgsqlParameter` binding.

> **Operational Caveats**: `xmin` is a 32-bit unsigned transaction ID subject to XID wraparound and `VACUUM FREEZE` (which may rewrite aged tuple headers to `FrozenTransactionId = 2` on older PostgreSQL versions), and logical dump/restore or cross-partition row movement assigns a new `xmin`. Prefer an explicit monotonic `BIGINT version` column when tokens must survive logical backup/restore or long-lived external caching. 

`XminConcurrencyToken` maps this column directly into an `IConcurrencyToken` without requiring additional table schema migration:

```sql
SELECT id, name, price, xmin FROM products WHERE id = @Id;
```

```csharp
// Read xmin directly as uint
uint xmin = reader.GetFieldValue<uint>(reader.GetOrdinal("xmin"));
var token = new XminConcurrencyToken(xmin);

// Compare against client token
bool isValid = token.Equals(expectedToken);
```

---

## 3. Explicit Row-Level Locking Helper (`FOR UPDATE`)

When pessimistic synchronization is strictly required by the domain within a transactional boundary:

```csharp
string sql = "SELECT * FROM accounts WHERE id = @Id"
    .WithLock(PostgreSqlLockMode.ForUpdateNoWait);

// Result:
// SELECT * FROM accounts WHERE id = @Id FOR UPDATE NOWAIT;
```

---

## 4. Dependency Injection

```csharp
// Optional composition-root marker (PostgreSqlConcurrencyErrorClassifier is stateless/static)
builder.Services.AddEricksonLopezConcurrencyPostgreSql();
```
