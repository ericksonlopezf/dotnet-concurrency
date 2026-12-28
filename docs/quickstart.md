# Quickstart Guide: 5-Minute Setup

> **Ecosystem:** `EricksonLopez.Concurrency` | **Target Framework:** `.NET 10.0 LTS` (`net10.0`) | **Runtime:** Native AOT Ready

---

## 1. Installation

Install the core concurrency library and optional integration packages via the .NET CLI:

```bash
# Core concurrency abstractions, striped CAS locking, and conflict modeling
dotnet add package EricksonLopez.Concurrency

# Optional ecosystem and persistence integrations
dotnet add package EricksonLopez.Concurrency.Result
dotnet add package EricksonLopez.Concurrency.Dapper
dotnet add package EricksonLopez.Concurrency.PostgreSql
dotnet add package EricksonLopez.Concurrency.Mediator
dotnet add package EricksonLopez.Concurrency.AspNetCore
```

---

## 2. Dependency Injection Registration

Register `EricksonLopez.Concurrency` services in `Program.cs` using explicit imports (`<ImplicitUsings>disable</ImplicitUsings>`):

```csharp
using System;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();

services.AddEricksonLopezConcurrency(options =>
{
    options.DefaultResolutionStrategy = ConflictResolutionStrategy.Reject;
    options.DefaultConflictClassification = ConcurrencyConflictClassification.Transient;
    options.EnableDiagnostics = true;
    options.RecordDetailedActivityTags = true;
    options.DefaultMaxAcquisitionTimeout = TimeSpan.FromSeconds(10);
    options.DefaultMaxExecutionTimeout = TimeSpan.FromSeconds(30);
    options.StripeCount = ConcurrencyOptions.CalculateDefaultStripeCount(Environment.ProcessorCount);
});
```

---

## 3. Minimal Functional Usage

### Step 1: Define a Versioned Domain Entity

Implement `IMutableVersionedEntity` on mutable domain entities (or `IVersionedEntity` on immutable `record`s returning a new instance with `Version + 1`):

```csharp
using EricksonLopez.Concurrency.Abstractions;

public sealed class BankAccount : IMutableVersionedEntity
{
    public string Id { get; init; } = string.Empty;
    public decimal Balance { get; set; }
    public long Version { get; set; }
}
```

### Step 2: Execute a Compare-And-Swap (CAS) State Transition

Use `IConcurrencyController.ExecuteCasAsync` to verify expected versions, serialize concurrent in-memory mutations via lock striping, and increment the entity version atomically:

```csharp
using System;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Concurrency.Abstractions;
using Microsoft.Extensions.DependencyInjection;

using ServiceProvider provider = services.BuildServiceProvider();
IConcurrencyController controller = provider.GetRequiredService<IConcurrencyController>();

var account = new BankAccount
{
    Id = "ACC-1001",
    Balance = 500.00m,
    Version = 1
};

CasResult<BankAccount> outcome = await controller.ExecuteCasAsync(
    entity: account,
    expected: ExpectedVersion.Specific(1),
    entityId: account.Id,
    mutate: static (acc, ct) =>
    {
        acc.Balance += 250.00m;
        return ValueTask.FromResult(acc);
    },
    cancellationToken: CancellationToken.None);

if (outcome.IsSuccess)
{
    Console.WriteLine($"Updated Balance: {outcome.Entity!.Balance:C}, New Version: {outcome.NewVersion.Value}");
}
else
{
    ConcurrencyConflict conflict = outcome.Conflict!;
    Console.WriteLine($"Conflict on {conflict.EntityType} ({conflict.EntityId}): Expected {conflict.ExpectedVersion}, Actual {conflict.ActualVersion}");
}
```

---

## 4. Next Steps

- **[Getting Started](getting-started.md)** — Full walkthrough with ASP.NET Core, Mediator, and Dapper.
- **[Compare-and-Swap Guide](compare-and-swap.md)** — Deep dive into striped locking and optimistic CAS boundaries.
- **[Conflict Resolution](conflict-resolution.md)** — Custom `IConcurrencyConflictResolver<TEntity>` strategies.
- **[Cookbook](cookbook.md)** — Production recipes for PostgreSQL `xmin`, SQL Server `ROWVERSION`, and HTTP `ETag` preconditions.
