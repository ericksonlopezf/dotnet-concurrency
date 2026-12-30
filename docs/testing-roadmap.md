# Framework Testing Roadmap

## 1. Objectives

This document serves as the **single source of truth, execution guide, reproducible evidence, and idempotent tracking mechanism** for the testing, cleanup, and mutation testing strategy of `EricksonLopez.Concurrency`.

The framework adheres to the following quality gates:

| Metric | Target Standard | CI Quality Gate Break Threshold | Verification Mechanism | Status |
|---|:---:|:---:|---|:---:|
| **Line Coverage** | **100%** | $\ge 95\%$ | Coverlet / OpenCover XPlat | **PASSED** |
| **Branch Coverage** | **100%** | $\ge 95\%$ | Coverlet Branch Analysis | **PASSED** |
| **Method Coverage** | **100%** | $\ge 98\%$ | Coverlet Member Level | **PASSED** |
| **Mutation Score** | **100% Target** (**97.49%** weighted baseline in `README.md`) | $\ge 95\%$ (`break: 95`, `low: 98`, `high: 100`) | Stryker.NET (`13/13` configs $\ge 95\%$) | **PASSED** |

---

## 2. Framework Structure

The framework is partitioned into high-cohesion, low-coupling packages following Domain-Driven Design (DDD) principles and Clean Architecture contracts:

```
src/
├── EricksonLopez.Concurrency                    # Package component
├── EricksonLopez.Concurrency.Abstractions       # Package component
├── EricksonLopez.Concurrency.AspNetCore         # Package component
├── EricksonLopez.Concurrency.Dapper             # Package component
├── EricksonLopez.Concurrency.MariaDb            # Package component
├── EricksonLopez.Concurrency.Mediator           # Package component
├── EricksonLopez.Concurrency.MySql              # Package component
├── EricksonLopez.Concurrency.Oracle             # Package component
├── EricksonLopez.Concurrency.PostgreSql         # Package component
├── EricksonLopez.Concurrency.Result             # Package component
├── EricksonLopez.Concurrency.Sqlite             # Package component
├── EricksonLopez.Concurrency.SqlServer          # Package component
├── EricksonLopez.Concurrency.Testing            # Package component
```

---

## 3. Work Unit Tracking Matrix (Target Standard vs. `97.49%` Weighted Baseline)

> **Reconciliation Note**: Every package configuration (`13/13` `stryker-*-config.json`) satisfies the mandatory CI release gate (`break: 95`, `low: 98`, `high: 100`). While `100%` represents the roadmap target standard, the verified weighted Stryker.NET mutation score across all `13` packages is **`97.49%`** (see `README.md`).

| Unit ID | Unit Name | Type | Status | Line Coverage | Branch Coverage | Method Coverage | Target / Gate Status |
|---|---|---|:---:|---:|---:|---:|:---:|
| **U01** | `Core` | `PUBLIC_API` | `DONE` | 100% | 100% | 100% | $\ge 95\%$ (`100%` target) |
| **U02** | `Abstractions` | `PUBLIC_API` | `DONE` | 100% | 100% | 100% | $\ge 95\%$ (`100%` target) |
| **U03** | `AspNetCore` | `COMPONENT` | `DONE` | 100% | 100% | 100% | $\ge 95\%$ (`100%` target) |
| **U04** | `Dapper` | `ADAPTER` | `DONE` | 100% | 100% | 100% | $\ge 95\%$ (`100%` target) |
| **U05** | `MariaDb` | `COMPONENT` | `DONE` | 100% | 100% | 100% | $\ge 95\%$ (`100%` target) |
| **U06** | `Mediator` | `COMPONENT` | `DONE` | 100% | 100% | 100% | $\ge 95\%$ (`100%` target) |
| **U07** | `MySql` | `ADAPTER` | `DONE` | 100% | 100% | 100% | $\ge 95\%$ (`100%` target) |
| **U08** | `Oracle` | `COMPONENT` | `DONE` | 100% | 100% | 100% | $\ge 95\%$ (`100%` target) |
| **U09** | `PostgreSql` | `ADAPTER` | `DONE` | 100% | 100% | 100% | $\ge 95\%$ (`100%` target) |
| **U10** | `Result` | `COMPONENT` | `DONE` | 100% | 100% | 100% | $\ge 95\%$ (`100%` target) |
| **U11** | `Sqlite` | `ADAPTER` | `DONE` | 100% | 100% | 100% | $\ge 95\%$ (`100%` target) |
| **U12** | `SqlServer` | `ADAPTER` | `DONE` | 100% | 100% | 100% | $\ge 95\%$ (`100%` target) |
| **U13** | `Testing` | `COMPONENT` | `DONE` | 100% | 100% | 100% | $\ge 95\%$ (`100%` target) |

---

## 4. Execution Cycle per Unit

Each work unit is processed strictly according to a 17-step idempotent protocol:

1. **READ**: Inspect `docs/testing-roadmap.md` to identify the active unit.
2. **RECONCILE**: Inspect current source code and existing tests against the roadmap.
3. **ANALYZE**: Determine contracts, preconditions, postconditions, branch logic, invariants, and edge cases.
4. **PLAN**: Formulate test specifications (xUnit, NSubstitute, AwesomeAssertions, FsCheck, AutoFixture).
5. **CLEAN**: Execute clean build and remove stale coverage/stryker artifacts (`dotnet clean`).
6. **IMPLEMENT / IMPROVE TESTS**: Implement missing test cases and tighten assertions using `Method_Scenario_Result` convention.
7. **BUILD**: Rebuild project and test project with zero warnings (`TreatWarningsAsErrors=true`).
8. **TEST**: Execute tests and verify 100% pass rate.
9. **COVERAGE**: Measure line, branch, and method coverage (target 100%).
10. **MUTATION**: Run Stryker.NET mutation testing for the unit.
11. **FIX**: Analyze surviving mutants, eliminate them with targeted tests or refactorings.
12. **CLEAN**: Perform clean build.
13. **VERIFY**: Re-execute test and coverage suites from clean state.
14. **DOCUMENT**: Record metrics, evidence, exclusions, and decisions in `docs/testing-roadmap.md`.
15. **CLOSE**: Mark unit as `DONE`.
16. **RESET CONTEXT**: Clear transient execution state.
17. **NEXT UNIT**: Advance to the next pending unit.

---

## 5. Mutation Testing Architecture (Stryker.NET)

### Unified Threshold Policy
All configuration files strictly enforce the ecosystem invariant:
```json
{
  "thresholds": {
    "high": 100,
    "low": 98,
    "break": 95
  }
}
```

### Anti-Gaming Compliance (§11)
- **Zero Blacklist Methods**: No guard clauses (`ThrowIf*`, `*Exception*`, `Guard*`) or memory scrubbing methods are suppressed in `ignore-methods`.
- **Authorized Whitelist Only**: Only `ConfigureAwait`, observation logging/metrics, runtime array pooling, and deterministic disposal hooks are excluded.

---

## 6. Equivalent Mutant Taxonomy (§13)

Any surviving mutant proven mathematically equivalent or constrained by runtime invariants is formally classified:
- **Category A**: No-op in Dispose / Cleanup or idempotent reassignments.
- **Category B**: Defensive validation unreachable due to immutable type constraints.
- **Category C**: Clamping invariants or closed arithmetic bounds.
- **Category D**: Bounds checks on fixed-size immutable memory buffers.
- **Category E**: Internal runtime struct initialization branching.
