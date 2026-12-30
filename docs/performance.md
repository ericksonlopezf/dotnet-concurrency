# Benchmarks & Allocation Profiles

## 1. Performance Mandate

`EricksonLopez.Concurrency` was architected under strict zero-allocation performance constraints. All core structures (`ConcurrencyVersion`, `ConcurrencyToken`, `ExpectedVersion`, `ActualVersion`) are `readonly record struct` value types, ensuring zero heap allocation on hot check paths.

---

## 2. BenchmarkDotNet Results

> **Environment:** `BenchmarkDotNet v0.15.8`, Linux Ubuntu 24.04.5 LTS (Noble Numbat), AMD EPYC 7763 3.15 GHz (4 logical, 2 physical cores), `.NET SDK 10.0.401` / `.NET 10.0.12` (`X64 RyuJIT x86-64-v3`). Measured outputs are stored in `benchmarks/results/results/*-report-github.md`. Note: `.NET 8.0` and `.NET 9.0` jobs in those archived report files show `NA` because multi-targeting for `.NET 8`/`9` was removed in `v3.0.0` (`BC-020`), and `benchmarks/results/baseline.json` defines regression gate ceilings rather than measured latencies. *(Canonical mirror: [docs/benchmarks-and-performance.md](benchmarks-and-performance.md)).*

| Benchmark Operation | Mean | StdDev | Gen0 | Allocated | Notes |
|---|---:|---:|---:|---:|---|
| `DirectVersionComparison` | **0.1350 ns** | 0.0033 ns | - | **0 B** | Stack value comparison |
| `CheckerCheckVersion` | **0.5336 ns** | 0.0063 ns | - | **0 B** | Zero-allocation version check hot path |
| `ResultConversion` | **3.4445 ns** | 0.0047 ns | - | **0 B** | Zero-allocation `CasResult<T>` to `Result<T>` conversion |
| `CheckerCheckToken` | **22.8653 ns** | 0.1262 ns | 0.0038 | **64 B** | Polymorphic `IConcurrencyToken` interface call (boxes 2 structs) |
| `ControllerExecuteCasAsync` | **182.1842 ns** | 0.0803 ns | - | **0 B** | Steady-state pooled lock path |
| `SingleWorkerUncontendedCas` | **201.6 ns** | 0.24 ns | 0.0029 | **48 B** | Uncontended single-worker CAS execution |
| `VersionPreconditionMismatchEvaluation` | **238.9 ns** | 3.44 ns | 0.0339 | **568 B** | Mismatch detection + `ConcurrencyConflict` enrichment |
| `RejectFatalConflictImmediately` | **106.5 ns** | 1.70 ns | 0.0129 | **216 B** | Immediate fatal conflict rejection |
| `ResolveTransientConflictWithMerge` | **115.2 ns** | 0.74 ns | 0.0134 | **224 B** | Domain merge conflict resolution |

---

## 3. Allocation & Throughput Analysis

1. **Zero Heap Allocations on Version Hot Paths**: `OptimisticConcurrencyChecker.CheckVersion`, `ExpectedVersion.Matches`, and `ConcurrencyVersion.TryParse(ReadOnlySpan<char>)` incur strictly **0 bytes** of heap allocation on the no-conflict path.
2. **Polymorphic Token & Conflict Allocation Trade-offs**: Passing struct tokens through polymorphic `IConcurrencyToken` (`CheckerCheckToken`) boxes each struct (`64 B` total across expected + actual), whereas generic `CheckToken<TToken>` avoids boxing. Detecting a mismatch allocates a `ConcurrencyConflict` record for diagnostic enrichment.
3. **Bounded Striped Lock Pooling**: `ConcurrencyController` reuses `RefCountedLock` (`SemaphoreSlim`) instances across keys up to `ConcurrencyOptions.MaxPooledLocks` (`4096` by default), preventing unbounded high-water-mark memory retention after transient cardinality bursts.

---

## 4. Running Benchmarks Locally

### One-Time Run (Short Job)
```bash
dotnet run \
  --project benchmarks/EricksonLopez.Concurrency.Benchmarks \
  -c Release \
  --framework net10.0 \
  -- --filter "*" --job short --runtimes net10.0 --exporters json markdown
```

### Full Weekly-Style Run (All Exporters)
```bash
dotnet run \
  --project benchmarks/EricksonLopez.Concurrency.Benchmarks \
  -c Release \
  --framework net10.0 \
  -- --filter "*" --runtimes net10.0 --exporters json markdown \
  --artifacts ./benchmarks/results
```

Benchmark results are saved to `benchmarks/results/`. Markdown summaries are committed to the repository by the `weekly-benchmarks.yml` workflow and used as the regression baseline by the `benchmark-regression-gate.yml` workflow on pull requests.

See [docs/ci-cd.md](ci-cd.md) for the benchmark regression gate configuration (default threshold: 5% regression).
