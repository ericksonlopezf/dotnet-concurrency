# Multi-Tenancy & Concurrency Isolation

## 1. Multi-Tenant Concurrency Isolation

In multi-tenant architectures, distinct tenants often share identical primary key formats or sequence numbering. `EricksonLopez.Concurrency` ensures that optimistic concurrency operations are strictly scoped to the active tenant.

```mermaid
graph LR
    subgraph Shared Database
        RowA["Tenant A | ID: 100 | Version: 2"]
        RowB["Tenant B | ID: 100 | Version: 1"]
    end

    ClientA[Tenant A Request] -->|WHERE id=100 AND tenant_id='A' AND version=2| RowA
    ClientB[Tenant B Request] -->|WHERE id=100 AND tenant_id='B' AND version=1| RowB
```

---

## 2. Multi-Tenant SQL Building

`OptimisticUpdateBuilder` includes first-class support for `tenant_id` clauses in generated SQL statements:

```csharp
string sql = OptimisticUpdateBuilder.BuildVersionedUpdate(
    tableName: "invoices",
    setClauses: "status = @Status, amount = @Amount",
    idColumn: "invoice_id",
    versionColumn: "version",
    tenantColumn: "tenant_id",
    idParam: "InvoiceId",
    versionParam: "ExpectedVersion",
    tenantParam: "TenantId");

// Generated SQL:
// UPDATE invoices 
// SET status = @Status, amount = @Amount, version = version + 1 
// WHERE invoice_id = @InvoiceId AND tenant_id = @TenantId AND version = @ExpectedVersion;
```

---

## 3. In-Memory `ExecuteCasAsync` Multi-Tenant Key Encoding

When using `IConcurrencyController.ExecuteCasAsync` in a multi-tenant process, never pass a raw local `entityId` (which causes cross-tenant lock contention) or a naive delimiter concatenation such as `$"{tenantId}_{entityId}"` (where `("org_a", "1")` and `("org", "a_1")` collide). Use length-prefixed canonical keys:

```csharp
string compositeEntityKey = string.Create(
    CultureInfo.InvariantCulture,
    $"{tenantId.Length}:{tenantId}:{invoiceId}");
```

---

## 4. PostgreSQL Row-Level Security (RLS) Compatibility

When enforcing PostgreSQL RLS inside an explicit transaction (`SELECT set_config('app.current_tenant_id', @TenantId, true)` on a `NOSUPERUSER NOBYPASSRLS` role; note PostgreSQL `SET LOCAL` does not accept bind parameters directly):
- `EricksonLopez.Concurrency.Dapper` statements inherit the active transaction-scoped RLS policy.
- An attempt by Tenant A to update a record belonging to Tenant B yields `0` rows affected, producing `ConcurrencyConflict.VersionMismatch` with `ActualVersion = null` without leaking whether the row exists in another tenant.
