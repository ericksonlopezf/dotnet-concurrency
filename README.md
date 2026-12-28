# EricksonLopez.Concurrency

Zero-allocation hot-path (`ConcurrencyToken` / `ExpectedVersion` value structs), Native AOT Optimistic Concurrency Control (OCC) and conflict resolution framework for .NET. Eliminates lost updates and race conditions across Dapper, ASP.NET Core, and relational databases.

[![CI](https://img.shields.io/github/actions/workflow/status/ericksonlopezf/dotnet-concurrency/ci.yml?branch=main&style=for-the-badge&logo=githubactions&logoColor=white&label=CI)](https://github.com/ericksonlopezf/dotnet-concurrency/actions)
[![Coverage](https://img.shields.io/codecov/c/github/ericksonlopezf/dotnet-concurrency?style=for-the-badge&logo=codecov&logoColor=white)](https://codecov.io/gh/ericksonlopezf/dotnet-concurrency)
[![Quality Gate](https://img.shields.io/sonar/quality_gate/ericksonlopezf_dotnet-concurrency?server=https%3A%2F%2Fsonarcloud.io&style=for-the-badge&logo=sonarcloud&logoColor=white)](https://sonarcloud.io/summary/new_code?id=ericksonlopezf_dotnet-concurrency)
[![Mutation Score](https://img.shields.io/badge/Mutation_Score-97.49%25-green?style=for-the-badge&logo=stryker&logoColor=white)](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/mutation-testing.md)
[![NuGet](https://img.shields.io/nuget/v/EricksonLopez.Concurrency?style=for-the-badge&logo=nuget&logoColor=white&color=512BD4)](https://www.nuget.org/packages/EricksonLopez.Concurrency)
[![NuGet Downloads](https://img.shields.io/nuget/dt/EricksonLopez.Concurrency?style=for-the-badge&logo=nuget&logoColor=white&color=004880)](https://www.nuget.org/packages/EricksonLopez.Concurrency)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg?style=for-the-badge)](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/LICENSE)
[![.NET](https://img.shields.io/badge/.NET_10_LTS-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com)
[![NativeAOT](https://img.shields.io/badge/NativeAOT-Compatible-brightgreen?style=for-the-badge)](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot)

---

**`EricksonLopez.Concurrency`** is an Optimistic Concurrency Control (OCC), conflict classification, and deterministic state synchronization library for **.NET 10 LTS** (`net10.0`). Architected with zero-allocation struct token hot paths (and bounded `RefCountedLock` / `SemaphoreSlim` pooling with `System.Threading.Lock` stripe synchronization per `ADR-013`), Dapper-first zero-roundtrip database execution, and Native AOT compatibility, it eliminates the silent data corruption of Lost Updates and TOCTOU (Time-of-Check to Time-of-Use) race conditions without requiring heavyweight ORM dependencies, distributed lock overhead, or unmanaged thread contention.

> **Scope Boundary (`ADR-002` / `ADR-061`):** `EricksonLopez.Concurrency` handles optimistic concurrency control (versions, tokens, `ETag`s, Dapper conditional updates) and in-process CAS. For cross-node advisory locks and lease-based fencing tokens, use [`EricksonLopez.DistributedLock`](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/adr/adr-002-rejection-of-distributed-locks-and-generic-mutexes-in-core.md).

---

## Table of Contents

- [What Problem It Solves](#-what-problem-it-solves)
  - [The Hidden Cost of Lost Updates & Race Conditions](#the-hidden-cost-of-lost-updates--race-conditions)
  - [How EricksonLopez.Concurrency Solves This](#how-ericksonlopezconcurrency-solves-this)
- [Key Features](#-key-features)
- [Ecosystem](#-ecosystem)
- [Documentation](#-documentation)
  - [Step-by-Step Interactive Showcase (Samples: Levels 00 to 11)](#-step-by-step-interactive-showcase-samples-levels-00-to-11)
  - [Technical Reference & Architecture Guides](#-technical-reference--architecture-guides)
- [Installation](#-installation)
  - [1. Core Engine & Abstractions (Required)](#1-core-engine--abstractions-required)
  - [2. Ecosystem & Pipeline Integrations (Optional)](#2-ecosystem--pipeline-integrations-optional)
  - [3. Database Dialect Providers (Select As Needed)](#3-database-dialect-providers-select-as-needed)
  - [4. Testing & Verification Doubles](#4-testing--verification-doubles)
- [Quick Start](#-quick-start)
  - [1. Define Versioned Domain Entities](#1-define-versioned-domain-entities)
  - [2. In-Memory Atomic Compare-And-Swap (CAS)](#2-in-memory-atomic-compare-and-swap-cas)
  - [3. Zero-Roundtrip Optimistic Updates with Dapper](#3-zero-roundtrip-optimistic-updates-with-dapper)
  - [4. Monadic Result Pipeline & Pattern Matching](#4-monadic-result-pipeline--pattern-matching)
  - [5. ASP.NET Core REST API & ETag Verification](#5-aspnet-core-rest-api--etag-verification)
- [Core Use Cases](#-core-use-cases)
  - [Use Case 1: Clean Architecture / CQRS Command Handler with Mediator](#use-case-1-clean-architecture--cqrs-command-handler-with-mediator)
  - [Use Case 2: Zero-Roundtrip Dapper Optimistic Repository Mutation](#use-case-2-zero-roundtrip-dapper-optimistic-repository-mutation)
  - [Use Case 3: High-Throughput In-Memory State Machine with CAS](#use-case-3-high-throughput-in-memory-state-machine-with-cas)
  - [Use Case 4: PostgreSQL SQLSTATE & Deadlock Classification](#use-case-4-postgresql-sqlstate--deadlock-classification)
  - [Use Case 5: RESTful Resource Mutation with RFC 7807 Problem Details & ETags](#use-case-5-restful-resource-mutation-with-rfc-7807-problem-details--etags)
  - [Use Case 6: Automated Domain Conflict Reconciliation & Merging](#use-case-6-automated-domain-conflict-reconciliation--merging)
- [Configuration & Integrations](#-configuration--integrations)
  - [Dependency Injection Registration](#dependency-injection-registration)
  - [OpenTelemetry Observability & Metrics](#opentelemetry-observability--metrics)
  - [Native AOT & Trimming Guarantees](#native-aot--trimming-guarantees)
- [Testing & Quality](#-testing--quality)
  - [Mock-Free Testing with FakeConcurrencyController](#mock-free-testing-with-fakeconcurrencycontroller)
  - [Stryker.NET Mutation Testing](#strykernet-mutation-testing)
- [Performance Benchmarks](#-performance-benchmarks)
  - [Primary Operations Benchmark](#primary-operations-benchmark)
  - [Allocation Profile Guarantees](#allocation-profile-guarantees)
- [Compatibility & Technical Matrix](#-compatibility--technical-matrix)
  - [Target Frameworks & Native AOT Compatibility](#target-frameworks--native-aot-compatibility)
  - [Database Dialect Feature Matrix](#database-dialect-feature-matrix)
  - [Domain Conflict to HTTP RFC 7807 / RFC 9457 Mapping Matrix](#domain-conflict-to-http-rfc-7807--rfc-9457-mapping-matrix)
- [Architecture & Design Principles](#-architecture--design-principles)
  - [Component Architecture](#component-architecture)
  - [In-Memory CAS State Machine](#in-memory-cas-state-machine)
  - [Architectural Demarcation: Concurrency vs Resilience (ADR-001)](#architectural-demarcation-concurrency-vs-resilience-adr-001)
  - [Distributed OCC, CAS & Fencing Guarantees](#distributed-occ-cas--fencing-guarantees)
- [Best Practices & Anti-Patterns](#-best-practices--anti-patterns)
- [Troubleshooting & Common Pitfalls](#-troubleshooting--common-pitfalls)
- [Part of the EricksonLopez Ecosystem](#-part-of-the-ericksonlopez-ecosystem)
- [Contributing](#-contributing)
  - [Prerequisites](#prerequisites)
  - [Development Workflow](#development-workflow)
- [License](#-license)

---

## 🎯 What Problem It Solves

### The Hidden Cost of Lost Updates & Race Conditions

In high-throughput, distributed cloud services and multi-user web applications, concurrent read-modify-write cycles present catastrophic data integrity hazards:

1. **Lost Updates (Silent Overwrites)**: When two clients read state at Version $N$ and submit independent mutations, the second write silently clobbers the first write's updates without raising an error.
2. **Time-of-Check to Time-of-Use (TOCTOU) Latency Windows**: Issuing a preceding `SELECT version FROM table` before an `UPDATE` introduces an unmanaged race window where competing transactions alter state between check and write.
3. **Heavyweight ORM Overhead & Impedance Mismatch**: Traditional full-featured ORMs introduce change-tracker graph overhead, dynamic runtime proxies, reflection bloat, and heap allocations solely to verify a row version.
4. **Distributed Lock Contention**: Distributed locking algorithms (such as Redis Redlock) introduce network roundtrips, single points of failure, clock-drift vulnerability, and severe throughput bottlenecks under contention.
5. **GC Pressure from Object Allocations**: Traditional libraries model version numbers and concurrency tokens as reference-type wrapper objects, generating millions of short-lived heap allocations and triggering Gen 0/1 garbage collection pauses on hot paths.

### How `EricksonLopez.Concurrency` Solves This

- ⚡ **Zero-Allocation Struct Primitives**: `ConcurrencyVersion`, `ExpectedVersion`, `ActualVersion`, and `ConcurrencyToken` are modeled as stack-allocated `readonly record struct` value types, guaranteeing **0 bytes allocated** on verification hot paths.
- 🗄️ **Zero-Roundtrip Conditional SQL Execution**: Dapper extensions execute atomic single-statement updates (`UPDATE ... WHERE id = @Id AND version = @ExpectedVersion`) and immediately classify `rowsAffected == 0` as a concurrency conflict without preceding queries.
- 🌐 **6-Engine Database Dialect & SQLSTATE Classification**: Automatically catches and classifies native database exceptions (deadlocks, serialization failures, lock timeouts) across PostgreSQL, SQL Server, MySQL, MariaDB, Oracle, and SQLite.
- 🔒 **In-Memory Atomic Compare-And-Swap (CAS)**: Provides thread-safe, fine-grained per-entity locking for in-memory state mutations via stripe-partitioned, reference-counted semaphore pools, with checked monotonic version increments (`checked(Value + 1)`).
- 📦 **Monadic CQRS & Web Pipeline Integration**: First-class HTTP `If-Match` / `ETag` parsing, RFC 7807 / RFC 9457 `ConcurrencyProblemDetails` middleware, and observability pipeline behaviors for `EricksonLopez.Mediator` and `EricksonLopez.Result`.

---

## ⚡ Key Features

- ⚡ **Zero-Allocation Version Hot Paths**: 0 bytes allocated for `ConcurrencyVersion` / `ExpectedVersion` comparisons and `ReadOnlySpan<char>` version parsing (~1.14 ns execution time; polymorphic `IConcurrencyToken` checks box struct tokens).
- 🔒 **Deterministic In-Memory CAS**: Thread-safe Compare-And-Swap state transitions with monotonic overflow-protected `checked` version increments.
- 🗄️ **Zero-Roundtrip Database Updates**: Atomic conditional write execution via Dapper without preceding `SELECT` queries.
- 🌐 **6-Engine Database Dialect Support**: PostgreSQL (`xmin`, SQLSTATE `40001`/`40P01`), SQL Server (`ROWVERSION`, Errors `1205`/`3960`), MySQL (`1213`/`1205`), MariaDB (`WAIT n`), Oracle (`ORA_ROWSCN`, `ORA-00060`), and SQLite (`SQLITE_BUSY`/`SQLITE_LOCKED`).
- 📦 **Monadic Result & CQRS Integration**: Fluent translation into `EricksonLopez.Result` and zero-overhead observability behaviors for `EricksonLopez.Mediator`.
- 🌐 **ASP.NET Core & RFC 7807 / RFC 9457**: Automatic HTTP 409 Conflict middleware, RFC 7807/9457 problem details, and ETag header management.
- 🧪 **Mock-Free Testing Suite**: `FakeConcurrencyController` test double with complete invocation recording and fluent `ConcurrencyConflictBuilder`.
- 📊 **Built-in OpenTelemetry Instrumentation**: Custom `ActivitySource` and `Meter` instruments tracking conflict rates, durations, and resolution outcomes.
- 🛡️ **Native AOT & Trimming Verified**: `12/13` packages are Native AOT compatible with zero dynamic code generation on hot paths (`EricksonLopez.Concurrency.Dapper` wraps `Dapper 2.1.x` `Reflection.Emit` — see [Compatibility Matrix](#-compatibility--technical-matrix)).

---

## 📦 Ecosystem

| Package | Version | Description |
|---|---|---|
| [`EricksonLopez.Concurrency.Abstractions`](https://www.nuget.org/packages/EricksonLopez.Concurrency.Abstractions) | [![NuGet](https://img.shields.io/nuget/v/EricksonLopez.Concurrency.Abstractions?style=flat-square)](https://www.nuget.org/packages/EricksonLopez.Concurrency.Abstractions) | Foundational zero-allocation structs, domain contracts, conflict models, and token abstractions (0 dependencies) |
| [`EricksonLopez.Concurrency`](https://www.nuget.org/packages/EricksonLopez.Concurrency) | [![NuGet](https://img.shields.io/nuget/v/EricksonLopez.Concurrency?style=flat-square)](https://www.nuget.org/packages/EricksonLopez.Concurrency) | Core concurrency controller, stateless optimistic checker, built-in resolvers, and OpenTelemetry instrumentation |
| [`EricksonLopez.Concurrency.Testing`](https://www.nuget.org/packages/EricksonLopez.Concurrency.Testing) | [![NuGet](https://img.shields.io/nuget/v/EricksonLopez.Concurrency.Testing?style=flat-square)](https://www.nuget.org/packages/EricksonLopez.Concurrency.Testing) | High-fidelity, mock-free `FakeConcurrencyController` test double and fluent `ConcurrencyConflictBuilder` |
| [`EricksonLopez.Concurrency.AspNetCore`](https://www.nuget.org/packages/EricksonLopez.Concurrency.AspNetCore) | [![NuGet](https://img.shields.io/nuget/v/EricksonLopez.Concurrency.AspNetCore?style=flat-square)](https://www.nuget.org/packages/EricksonLopez.Concurrency.AspNetCore) | RFC 7807/9457 HTTP 409 ProblemDetails middleware, Minimal API extensions, and `If-Match`/`ETag` header binding |
| [`EricksonLopez.Concurrency.Dapper`](https://www.nuget.org/packages/EricksonLopez.Concurrency.Dapper) | [![NuGet](https://img.shields.io/nuget/v/EricksonLopez.Concurrency.Dapper?style=flat-square)](https://www.nuget.org/packages/EricksonLopez.Concurrency.Dapper) | Zero-roundtrip conditional SQL execution extensions (`ExecuteOptimisticAsync`) and dynamic query builder |
| [`EricksonLopez.Concurrency.Mediator`](https://www.nuget.org/packages/EricksonLopez.Concurrency.Mediator) | [![NuGet](https://img.shields.io/nuget/v/EricksonLopez.Concurrency.Mediator?style=flat-square)](https://www.nuget.org/packages/EricksonLopez.Concurrency.Mediator) | CQRS pipeline observability behavior for `EricksonLopez.Mediator` tracking command concurrency telemetry |
| [`EricksonLopez.Concurrency.Result`](https://www.nuget.org/packages/EricksonLopez.Concurrency.Result) | [![NuGet](https://img.shields.io/nuget/v/EricksonLopez.Concurrency.Result?style=flat-square)](https://www.nuget.org/packages/EricksonLopez.Concurrency.Result) | Functional monadic extensions translating CAS outcomes and conflicts into `Result<T>` and structured `Error` models |
| [`EricksonLopez.Concurrency.PostgreSql`](https://www.nuget.org/packages/EricksonLopez.Concurrency.PostgreSql) | [![NuGet](https://img.shields.io/nuget/v/EricksonLopez.Concurrency.PostgreSql?style=flat-square)](https://www.nuget.org/packages/EricksonLopez.Concurrency.PostgreSql) | PostgreSQL SQLSTATE error classifier (`40001`, `40P01`), system `xmin` tokens, and `FOR UPDATE` query locking |
| [`EricksonLopez.Concurrency.SqlServer`](https://www.nuget.org/packages/EricksonLopez.Concurrency.SqlServer) | [![NuGet](https://img.shields.io/nuget/v/EricksonLopez.Concurrency.SqlServer?style=flat-square)](https://www.nuget.org/packages/EricksonLopez.Concurrency.SqlServer) | SQL Server `ROWVERSION`/`TIMESTAMP` binary token parser, error classifier (`1205`, `3960`), and table hints |
| [`EricksonLopez.Concurrency.MySql`](https://www.nuget.org/packages/EricksonLopez.Concurrency.MySql) | [![NuGet](https://img.shields.io/nuget/v/EricksonLopez.Concurrency.MySql?style=flat-square)](https://www.nuget.org/packages/EricksonLopez.Concurrency.MySql) | MySQL error classifier (`1213` deadlock, `1205` timeout) and `FOR UPDATE NOWAIT / SKIP LOCKED` extensions |
| [`EricksonLopez.Concurrency.MariaDb`](https://www.nuget.org/packages/EricksonLopez.Concurrency.MariaDb) | [![NuGet](https://img.shields.io/nuget/v/EricksonLopez.Concurrency.MariaDb?style=flat-square)](https://www.nuget.org/packages/EricksonLopez.Concurrency.MariaDb) | MariaDB error classifier and timed `FOR UPDATE WAIT n` locking clause generation extensions |
| [`EricksonLopez.Concurrency.Oracle`](https://www.nuget.org/packages/EricksonLopez.Concurrency.Oracle) | [![NuGet](https://img.shields.io/nuget/v/EricksonLopez.Concurrency.Oracle?style=flat-square)](https://www.nuget.org/packages/EricksonLopez.Concurrency.Oracle) | Oracle `ORA_ROWSCN` token, ORA error classifier (`ORA-00060`, `ORA-08177`), and `FOR UPDATE WAIT n` helpers |
| [`EricksonLopez.Concurrency.Sqlite`](https://www.nuget.org/packages/EricksonLopez.Concurrency.Sqlite) | [![NuGet](https://img.shields.io/nuget/v/EricksonLopez.Concurrency.Sqlite?style=flat-square)](https://www.nuget.org/packages/EricksonLopez.Concurrency.Sqlite) | SQLite result code classifier (`SQLITE_BUSY` 5, `SQLITE_LOCKED` 6, `SQLITE_CONSTRAINT` 19) |

---

## 📚 Documentation

> 🌐 **Official Portal & Landing Page:** [https://ericksonlopez.dev/libraries/concurrency/](https://ericksonlopez.dev/libraries/concurrency/)  
> 📖 **Conceptual Guides & API Reference:** [https://ericksonlopez.dev/docs/concurrency/](https://ericksonlopez.dev/docs/concurrency/) | [https://ericksonlopez.dev/api-reference/concurrency/](https://ericksonlopez.dev/api-reference/concurrency/)  
> 💻 **GitHub Documentation Hub:** [https://github.com/ericksonlopezf/dotnet-concurrency/tree/main/docs](https://github.com/ericksonlopezf/dotnet-concurrency/tree/main/docs)

### 🎓 Step-by-Step Interactive Showcase (Samples: Levels 00 to 11)

The repository provides an executable 12-level reference application in [`samples/EricksonLopez.Concurrency.Showcase`](https://github.com/ericksonlopezf/dotnet-concurrency/tree/main/samples/EricksonLopez.Concurrency.Showcase) (with overview in [`docs/showcase-guide.md`](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/showcase-guide.md); `docs/showcase/` hosts the AST `api-inventory.md` and `functional-map.md`, while the 12 progressive levels live in `samples/`): `dotnet run --project samples/EricksonLopez.Concurrency.Showcase/EricksonLopez.Concurrency.Showcase.csproj -c Release -- --all`.

| Level | Topic | Source Reference | Description |
|---|---|---|---|
| [**Level 00**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/samples/EricksonLopez.Concurrency.Showcase/Levels/Level00_Conceptual.cs) | **Conceptual & Design Principles** | [`Level00_Conceptual.cs`](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/samples/EricksonLopez.Concurrency.Showcase/Levels/Level00_Conceptual.cs) | Motivation, Lost Updates problem, Redis Redlock comparison, zero-allocation structs, and Native AOT guarantees |
| [**Level 01**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/samples/EricksonLopez.Concurrency.Showcase/Levels/Level01_QuickStart.cs) | **Quick Start & DI Setup** | [`Level01_QuickStart.cs`](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/samples/EricksonLopez.Concurrency.Showcase/Levels/Level01_QuickStart.cs) | Dependency injection configuration with `AddEricksonLopezConcurrency`, `IVersionedEntity`, and `IConcurrencyController` |
| [**Level 02**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/samples/EricksonLopez.Concurrency.Showcase/Levels/Level02_FullConfiguration.cs) | **Full Configuration** | [`Level02_FullConfiguration.cs`](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/samples/EricksonLopez.Concurrency.Showcase/Levels/Level02_FullConfiguration.cs) | `ConcurrencyOptions` configuration, custom conflict resolvers (`AddConflictResolver`), and 6-engine database provider DI |
| [**Level 03**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/samples/EricksonLopez.Concurrency.Showcase/Levels/Level03_RealWorldUseCases.cs) | **Real-World Use Cases** | [`Level03_RealWorldUseCases.cs`](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/samples/EricksonLopez.Concurrency.Showcase/Levels/Level03_RealWorldUseCases.cs) | Strongly typed versions `IVersionedEntity<T>`, `ExpectedVersion` semantics (`New`, `Exists`, `Specific`, `Any`), and ETags |
| [**Level 04**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/samples/EricksonLopez.Concurrency.Showcase/Levels/Level04_AdvancedIntegration.cs) | **Advanced Dapper Integration** | [`Level04_AdvancedIntegration.cs`](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/samples/EricksonLopez.Concurrency.Showcase/Levels/Level04_AdvancedIntegration.cs) | Dapper zero-roundtrip execution with `OptimisticUpdateBuilder`, `ExecuteOptimisticAsync`, and monadic Result mapping |
| [**Level 05**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/samples/EricksonLopez.Concurrency.Showcase/Levels/Level05_ProcessingAndConcurrency.cs) | **Processing & Concurrency** | [`Level05_ProcessingAndConcurrency.cs`](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/samples/EricksonLopez.Concurrency.Showcase/Levels/Level05_ProcessingAndConcurrency.cs) | In-memory Compare-And-Swap (`ExecuteCasAsync`), atomic state transitions, and 10-task parallel race condition simulation |
| [**Level 06**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/samples/EricksonLopez.Concurrency.Showcase/Levels/Level06_ErrorHandlingAndClassification.cs) | **Error Handling & Classification** | [`Level06_ErrorHandlingAndClassification.cs`](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/samples/EricksonLopez.Concurrency.Showcase/Levels/Level06_ErrorHandlingAndClassification.cs) | Database error classification matrix for PostgreSQL, SQL Server, MySQL, MariaDB, Oracle, SQLite, and exceptions |
| [**Level 07**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/samples/EricksonLopez.Concurrency.Showcase/Levels/Level07_ScalabilityAndThroughput.cs) | **Scalability & Throughput** | [`Level07_ScalabilityAndThroughput.cs`](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/samples/EricksonLopez.Concurrency.Showcase/Levels/Level07_ScalabilityAndThroughput.cs) | Zero-allocation verification (0 bytes heap allocated across 1,000,000 checks at 50M+ ops/sec) and OpenTelemetry |
| [**Level 08**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/samples/EricksonLopez.Concurrency.Showcase/Levels/Level08_CustomizationAndExtensibility.cs) | **Customization & Extensibility** | [`Level08_CustomizationAndExtensibility.cs`](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/samples/EricksonLopez.Concurrency.Showcase/Levels/Level08_CustomizationAndExtensibility.cs) | Implementing `IConcurrencyConflictResolver<T>`, domain 3-way merging, `LastWriteWinsConflictResolver`, and retry resolvers |
| [**Level 09**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/samples/EricksonLopez.Concurrency.Showcase/Levels/Level09_SpecializedTokensAndLocking.cs) | **Specialized Tokens & Locking** | [`Level09_SpecializedTokensAndLocking.cs`](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/samples/EricksonLopez.Concurrency.Showcase/Levels/Level09_SpecializedTokensAndLocking.cs) | Native database tokens (`xmin`, `ROWVERSION`, `ORA_ROWSCN`) and pessimistic query locking helpers (`FOR UPDATE`, `UPDLOCK`) |
| [**Level 10**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/samples/EricksonLopez.Concurrency.Showcase/Levels/Level10_EnterpriseArchitecture.cs) | **Enterprise Architecture** | [`Level10_EnterpriseArchitecture.cs`](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/samples/EricksonLopez.Concurrency.Showcase/Levels/Level10_EnterpriseArchitecture.cs) | Clean Architecture + CQRS with `EricksonLopez.Mediator`, multi-tenancy isolation, test double harness, and RFC 7807 |
| [**Level 11**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/samples/EricksonLopez.Concurrency.Showcase/Levels/Level11_ComprehensiveApiCoverageDemo.cs) | **Comprehensive Public API Verification** | [`Level11_ComprehensiveApiCoverageDemo.cs`](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/samples/EricksonLopez.Concurrency.Showcase/Levels/Level11_ComprehensiveApiCoverageDemo.cs) | Exhaustive executable verification across 16 sections (CasResult, ConcurrencyConflict, fluent builder, database classifiers, metadata propagation, and AOT invariants) |

---

### 📖 Technical Reference & Architecture Guides

#### Core Architecture & Standards
- [**System Overview**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/overview.md) — Comprehensive architectural blueprint, domain boundaries, and design guarantees.
- [**Architectural Standards**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/architecture.md) — Layer topology, dependency rules, and zero-allocation constraints.
- [**Functional Architecture & Flows**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/architecture-flow.md) — Sequence diagrams, CAS state machines, and component interactions.
- [**Architectural Decision Records (ADRs)**](https://github.com/ericksonlopezf/dotnet-concurrency/tree/main/docs/adr) — 13 formal ADRs documenting design rationale, boundary guarantees, and rejected alternatives (also see [Summary Index](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/adr-decisions.md)).
- [**Architecture Tests**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/architecture-tests.md) — Automated BCL `System.Reflection` layer boundary and reference isolation enforcement.

#### API Reference & Patterns
- [**Public API Reference**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/api-reference.md) — Exhaustive Microsoft Learn 12-section contract documentation for structs, classes, interfaces, and options.
- [**Showcase Public API Inventory**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/showcase/api-inventory.md) — Authoritative 9-column AST inventory of all 13 `src/` packages (`100.00%` Showcase coverage).
- [**Showcase Functional Map**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/showcase/functional-map.md) — Archetype II end-to-end transitions and the 5 formal invariant axes.
- [**API Inventory**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/api-inventory.md) — Complete surface inventory of public types, constructors, and methods.
- [**Cookbook & Recipes**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/cookbook.md) — 15 ready-to-use production recipes covering REST APIs, Dapper, CAS, Native AOT, and testing.
- [**Package Reference & Compatibility**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/packages.md) — Complete 13-package matrix and dependency topology.
- [**Features & Compatibility Matrix**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/master-feature-matrix.md) — Target framework matrix, diagnostics, and HTTP status codes.
- [**Optimistic Concurrency Mechanics**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/optimistic-concurrency.md) — Theoretical foundation and mathematical model of OCC.
- [**Concurrency Tokens Guide**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/concurrency-tokens.md) — Opaque tokens, UUIDs, ETags, and binary hashes.
- [**Version Control & Semantics**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/version-control.md) — Monotonic checked transitions and version pre-conditions.
- [**Compare-And-Swap (CAS) Guide**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/compare-and-swap.md) — Stripe-partitioned in-memory atomic state transitions with reentrancy detection.
- [**Conflict Detection Mechanics**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/conflict-detection.md) — Classification engine and conflict taxonomy.
- [**Conflict Resolution Strategies**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/conflict-resolution.md) — Reject, Last-Write-Wins, domain merging, and refresh-and-retry.
- [**Pessimistic Concurrency Guide**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/pessimistic-concurrency.md) — Safe query locking hints and lock modes.

#### Integration Guides
- [**Dapper Integration**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/dapper-integration.md) — Zero-roundtrip conditional SQL execution and query builders.
- [**ASP.NET Core & RFC 7807 Integration**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/aspnetcore-integration.md) — Middleware, ProblemDetails, and HTTP ETag headers.
- [**Mediator Integration**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/mediator-integration.md) — CQRS command pipeline behaviors and telemetry.
- [**Result Pattern Integration**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/result-integration.md) — Functional monadic mapping and error factories.
- [**PostgreSQL Integration**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/postgresql-integration.md) — `xmin` tokens, SQLSTATE classifiers, and locking.
- [**SQL Server Integration**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/sqlserver-integration.md) — `ROWVERSION` tokens, error numbers, and table hints.
- [**MySQL & MariaDB Integration**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/mysql-mariadb-integration.md) — Lock wait timeouts and lock clauses.
- [**Oracle Integration**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/oracle-integration.md) — `ORA_ROWSCN` tokens and ORA error classifiers.
- [**SQLite Integration**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/sqlite-integration.md) — Embedded database result code classification.
- [**Multi-Tenancy & Isolation**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/multi-tenancy.md) — Multi-tenant SQL partitioning in optimistic updates.
- [**Resilience & Retry Boundaries**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/resilience-integration.md) — ADR-001 separation between concurrency and retry policies.
- [**Idempotency vs Concurrency**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/idempotency-integration.md) — Architectural distinctions between idempotency and state synchronization.
- [**Transactions & Isolation**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/transactions.md) — Transaction coordination across isolation levels.

#### Quality, Operations & Comparison
- [**Testing & Mock-Free Doubles**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/testing.md) — `FakeConcurrencyController` and test harness.
- [**Testing Roadmap & Architecture**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/testing-roadmap.md) — Comprehensive test architecture and verification strategy.
- [**Mutation Testing Guide**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/mutation-testing.md) — Stryker.NET quality gates, per-package configs, and thresholds.
- [**Native AOT Compatibility Guide**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/aot.md) — Trimming, Native AOT compilation, and smoke testing.
- [**Telemetry & Metrics Guide**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/telemetry-and-metrics.md) — OpenTelemetry `ActivitySource` and `Meter` instruments.
- [**Benchmarks & Allocation Profiles**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/performance.md) — BenchmarkDotNet methodology and allocation verification (also available at [`docs/benchmarks-and-performance.md`](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/benchmarks-and-performance.md)).
- [**CI/CD Pipeline Specifications**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/ci-cd.md) — GitHub Actions workflows and quality gates.
- [**Failure Modes & Threat Model**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/failure-modes.md) — Security threat model and failure analysis.
- [**Migration Guide (v2 to v3)**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/migration-v3.md) — Breaking changes and upgrade path from `2.0.0` to `3.0.0`.
- [**Migration Guide**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/migration-guide.md) — Migrating from legacy locks or manual versioning.
- [**Comparison vs Entity Framework Core**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/vs-ef-core.md) — In-depth architectural trade-off analysis.
- [**Frequently Asked Questions (FAQ)**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/faq.md) — Architecture, runtime, and diagnostic answers.
- [**Best Practices Guide**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/best-practices.md) — Enterprise patterns and architectural guardrails.
- [**Troubleshooting Guide**](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/troubleshooting.md) — Diagnostics, triage procedures, and remediation.

---

## 📥 Installation

Install the packages via the .NET CLI:

### 1. Core Engine & Abstractions (Required)

```bash
# Core controller, optimistic checker, and OpenTelemetry instrumentation
dotnet add package EricksonLopez.Concurrency

# Or zero-dependency abstractions only for domain model projects
dotnet add package EricksonLopez.Concurrency.Abstractions
```

### 2. Ecosystem & Pipeline Integrations (Optional)

```bash
# Dapper zero-roundtrip conditional SQL execution
dotnet add package EricksonLopez.Concurrency.Dapper

# Monadic Result and structured Error mapping
dotnet add package EricksonLopez.Concurrency.Result

# CQRS command pipeline behavior for EricksonLopez.Mediator
dotnet add package EricksonLopez.Concurrency.Mediator

# ASP.NET Core RFC 7807/9457 ProblemDetails middleware and ETags
dotnet add package EricksonLopez.Concurrency.AspNetCore
```

### 3. Database Dialect Providers (Select As Needed)

```bash
# PostgreSQL xmin token and SQLSTATE error classifier
dotnet add package EricksonLopez.Concurrency.PostgreSql

# SQL Server ROWVERSION binary token and SqlException classifier
dotnet add package EricksonLopez.Concurrency.SqlServer

# MySQL error code classifier and row locking helpers
dotnet add package EricksonLopez.Concurrency.MySql

# MariaDB error classifier and timed WAIT n locking extensions
dotnet add package EricksonLopez.Concurrency.MariaDb

# Oracle ORA_ROWSCN token and ORA error classifier
dotnet add package EricksonLopez.Concurrency.Oracle

# SQLite busy/locked result code classifier
dotnet add package EricksonLopez.Concurrency.Sqlite
```

### 4. Testing & Verification Doubles

```bash
# Mock-free FakeConcurrencyController and ConcurrencyConflictBuilder for test suites
dotnet add package EricksonLopez.Concurrency.Testing
```

---

## 🚀 Quick Start

### 1. Define Versioned Domain Entities

Implement `IVersionedEntity` for immutable version inspection or `IMutableVersionedEntity` when the controller automatically manages version transitions:

```csharp
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Concurrency.Abstractions;

// Implement IMutableVersionedEntity so the controller automatically advances
// Version after a successful CAS mutation. Use IVersionedEntity for read-only
// version inspection in non-CAS contexts.
public sealed class CustomerAccount : IMutableVersionedEntity
{
    public string Id { get; init; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public decimal Balance { get; set; }
    public long Version { get; set; } = 1;
}
```

### 2. In-Memory Atomic Compare-And-Swap (CAS)

Perform thread-safe in-memory state mutations with checked monotonic version increments:

```csharp
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.Controllers;

var controller = new ConcurrencyController();
var account = new CustomerAccount { Id = "ACC-101", Balance = 500m, Version = 1 };

// Attempt atomic CAS mutation
CasResult<CustomerAccount> casResult = await controller.ExecuteCasAsync(
    entity: account,
    expected: ExpectedVersion.Specific(1),
    entityId: account.Id,
    mutate: static (acc, ct) =>
    {
        acc.Balance += 150m;
        return ValueTask.FromResult(acc);
    },
    cancellationToken: CancellationToken.None);

if (casResult.IsSuccess)
{
    Console.WriteLine($"Updated Balance: {casResult.Entity.Balance}, Version: {casResult.NewVersion}");
}
else
{
    Console.WriteLine($"Conflict detected: {casResult.Conflict.ConflictType}");
}
```

### 3. Zero-Roundtrip Optimistic Updates with Dapper

Execute conditional database updates without preceding `SELECT` queries:

```csharp
using System.Data;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.Dapper;
using EricksonLopez.Concurrency.Result;
using EricksonLopez.Result;

public async Task<Result> UpdateBalanceAsync(
    IDbConnection connection,
    string accountId,
    decimal newBalance,
    ExpectedVersion expectedVersion,
    CancellationToken ct)
{
    string sql = OptimisticUpdateBuilder.BuildVersionedUpdate(
        tableName: "accounts",
        setClauses: "balance = @Balance",
        idColumn: "id",
        versionColumn: "version");

    ConcurrencyConflict? conflict = await connection.ExecuteOptimisticAsync(
        sql: sql,
        param: new { Id = accountId, Balance = newBalance, ExpectedVersion = (long)expectedVersion.Version },
        expectedVersion: expectedVersion,
        entityId: accountId,
        entityType: nameof(CustomerAccount),
        cancellationToken: ct);

    return conflict.ToResult();
}
```

### 4. Monadic Result Pipeline & Pattern Matching

Integrate CAS outcomes into railway-oriented functional pipelines with `EricksonLopez.Result`:

```csharp
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.Controllers;
using EricksonLopez.Concurrency.Result;
using EricksonLopez.Result;

public async Task<Result<CustomerAccount>> CreditAccountMonadicAsync(
    IConcurrencyController controller,
    CustomerAccount account,
    decimal creditAmount,
    CancellationToken ct)
{
    CasResult<CustomerAccount> casOutcome = await controller.ExecuteCasAsync(
        entity: account,
        expected: ExpectedVersion.Specific(account.Version),
        entityId: account.Id,
        mutate: (acc, _) =>
        {
            acc.Balance += creditAmount;
            return ValueTask.FromResult(acc);
        },
        cancellationToken: ct);

    // Converts CasResult<T> directly into a monadic Result<T>
    Result<CustomerAccount> result = casOutcome.ToResult();

    return result.Match(
        onSuccess: updated => Result<CustomerAccount>.Success(updated),
        onFailure: error => Result<CustomerAccount>.Failure(error));
}
```

### 5. ASP.NET Core REST API & ETag Verification

Validate HTTP `If-Match` headers and return RFC 7807/9457 `409 Conflict` responses:

```csharp
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.AspNetCore.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddEricksonLopezConcurrency();
builder.Services.AddConcurrencyAspNetCore();

var app = builder.Build();
app.UseConcurrencyConflictHandling(); // Automatically translates ConcurrencyException to HTTP 409

app.MapPut("/api/v1/accounts/{id}", async (string id, HttpRequest request, HttpResponse response, IConcurrencyController controller) =>
{
    // Extract version from HTTP If-Match header
    ExpectedVersion? expectedVersion = request.GetExpectedConcurrencyVersion();
    if (!expectedVersion.HasValue)
    {
        return Results.StatusCode(StatusCodes.Status428PreconditionRequired);
    }
    
    // Validate precondition
    CustomerAccount entity = await LoadAccountAsync(id);
    ConcurrencyConflict? conflict = controller.VerifyVersion(
        entity, 
        expectedVersion.Value, 
        id);

    if (conflict is not null)
    {
        return Results.Extensions.ConcurrencyConflict(conflict, request.Path);
    }

    // Mutate and set new ETag header
    entity.Balance += 100m;
    entity.Version++;
    response.SetConcurrencyETag(entity.Version);
    
    return Results.Ok(entity);
});
```

---

## 💡 Core Use Cases

### Use Case 1: Clean Architecture / CQRS Command Handler with Mediator

Decorate CQRS commands with `IConcurrencyAwareRequest<TResponse>` for automatic pipeline observability and verification:

```csharp
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.Mediator;
using EricksonLopez.Concurrency.Result;
using EricksonLopez.Mediator;
using EricksonLopez.Result;

// 1. Define Concurrency-Aware CQRS Command
public sealed record DepositFundsCommand(
    string AccountId,
    decimal Amount,
    ExpectedVersion ExpectedVersion) : ICommand<Result<CustomerAccount>>, IConcurrencyAwareRequest<Result<CustomerAccount>>
{
    ExpectedVersion? IConcurrencyAwareRequest.ExpectedVersion => ExpectedVersion;
}

// 2. Command Handler with Explicit Invariant Verification
public sealed class DepositFundsCommandHandler : ICommandHandler<DepositFundsCommand, Result<CustomerAccount>>
{
    private readonly IAccountRepository _repository;
    private readonly IConcurrencyController _concurrencyController;

    public DepositFundsCommandHandler(
        IAccountRepository repository,
        IConcurrencyController concurrencyController)
    {
        _repository = repository;
        _concurrencyController = concurrencyController;
    }

    public async ValueTask<Result<CustomerAccount>> Handle(
        DepositFundsCommand request,
        CancellationToken cancellationToken)
    {
        CustomerAccount? account = await _repository.GetByIdAsync(request.AccountId, cancellationToken);
        if (account is null)
        {
            return Result<CustomerAccount>.Failure(Error.NotFound("Account.NotFound", "Account not found."));
        }

        // Verify version constraint
        ConcurrencyConflict? conflict = _concurrencyController.VerifyVersion(
            account, 
            request.ExpectedVersion, 
            account.Id);

        if (conflict is not null)
        {
            return Result<CustomerAccount>.Failure(ConcurrencyErrors.FromConflict(conflict));
        }

        account.Balance += request.Amount;
        account.Version++;
        await _repository.SaveAsync(account, cancellationToken);

        return Result<CustomerAccount>.Success(account);
    }
}
```

### Use Case 2: Zero-Roundtrip Dapper Optimistic Repository Mutation

Eliminate the race window of preceding `SELECT` queries by issuing atomic conditional updates:

```csharp
using System.Data;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.Dapper;
using EricksonLopez.Concurrency.Result;
using EricksonLopez.Result;

public sealed class DapperOrderRepository
{
    private readonly IDbConnection _db;

    public DapperOrderRepository(IDbConnection db) => _db = db;

    public async Task<Result> UpdateOrderStatusAsync(
        string orderId,
        string newStatus,
        ExpectedVersion expectedVersion,
        CancellationToken ct)
    {
        string sql = OptimisticUpdateBuilder.BuildVersionedUpdate(
            tableName: "orders",
            setClauses: "status = @Status",
            idColumn: "order_id",
            versionColumn: "version",
            idParam: "OrderId",
            versionParam: "ExpectedVersion");

        ConcurrencyConflict? conflict = await _db.ExecuteOptimisticAsync(
            sql: sql,
            param: new
            {
                OrderId = orderId,
                Status = newStatus,
                ExpectedVersion = (long)expectedVersion.Version
            },
            expectedVersion: expectedVersion,
            entityId: orderId,
            entityType: "Order",
            cancellationToken: ct);

        if (conflict is not null)
        {
            return Result.Failure(ConcurrencyErrors.FromConflict(conflict));
        }

        return Result.Success();
    }
}
```

### Use Case 3: High-Throughput In-Memory State Machine with CAS

Perform thread-safe, per-entity-isolated atomic transitions for in-memory stock reservation or wallet ledger balances:

```csharp
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.Controllers;

// Implement IMutableVersionedEntity so the controller automatically advances
// Version after a successful CAS mutation.
public sealed class InventoryStock : IMutableVersionedEntity
{
    public string Sku { get; init; } = string.Empty;
    public int AvailableUnits { get; set; }
    public long Version { get; set; } = 1;
}

public async Task<CasResult<InventoryStock>> ReserveStockAsync(
    IConcurrencyController controller,
    InventoryStock currentStock,
    int unitsToReserve,
    CancellationToken ct)
{
    return await controller.ExecuteCasAsync(
        entity: currentStock,
        expected: ExpectedVersion.Specific(currentStock.Version),
        entityId: currentStock.Sku,
        mutate: (stock, cancellationToken) =>
        {
            if (stock.AvailableUnits < unitsToReserve)
            {
                throw new InvalidOperationException($"Insufficient inventory for SKU {stock.Sku}.");
            }

            stock.AvailableUnits -= unitsToReserve;
            return ValueTask.FromResult(stock);
        },
        cancellationToken: ct);
}
```

### Use Case 4: PostgreSQL SQLSTATE & Deadlock Classification

Catch native database serialization failures and deadlocks, converting them into typed domain errors:

```csharp
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.PostgreSql;
using EricksonLopez.Concurrency.Result;
using EricksonLopez.Result;
using Npgsql;

public async Task<Result<T>> ExecuteWithConflictClassificationAsync<T>(
    Func<Task<T>> databaseAction,
    string entityId,
    string entityType)
{
    try
    {
        T result = await databaseAction();
        return Result<T>.Success(result);
    }
    catch (PostgresException pgEx)
    {
        // Classifies SQLSTATE 40001 (serialization failure), 40P01 (deadlock), 55P03 (lock unavailable)
        ConcurrencyConflict? conflict = PostgreSqlConcurrencyErrorClassifier.ToConcurrencyConflict(
            pgEx,
            entityId: entityId,
            entityType: entityType,
            operation: "DatabaseExecution");

        if (conflict is not null)
        {
            return Result<T>.Failure(ConcurrencyErrors.FromConflict(conflict));
        }

        throw; // Non-concurrency database exception
    }
}
```

### Use Case 5: RESTful Resource Mutation with RFC 7807 Problem Details & ETags

Handle HTTP `If-Match` validation and return RFC 7807/9457 `409 Conflict` problem details:

```csharp
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.AspNetCore.Extensions;
using Microsoft.AspNetCore.Http;

public sealed class UserProfileEndpoint
{
    public static async Task<IResult> UpdateProfile(
        string userId,
        HttpRequest request,
        HttpResponse response,
        UserProfileDto dto,
        IUserProfileRepository repo,
        IConcurrencyController controller)
    {
        // Parse HTTP If-Match header (e.g. If-Match: "3")
        ExpectedVersion? expectedVersion = request.GetExpectedConcurrencyVersion();
        if (!expectedVersion.HasValue)
        {
            return Results.StatusCode(StatusCodes.Status428PreconditionRequired);
        }

        UserProfile? profile = await repo.GetByIdAsync(userId);
        if (profile is null) return Results.NotFound();

        ConcurrencyConflict? conflict = controller.VerifyVersion(
            profile, 
            expectedVersion.Value, 
            userId);

        if (conflict is not null)
        {
            // Returns HTTP 409 Conflict with RFC 7807 ConcurrencyProblemDetails JSON payload
            return Results.Extensions.ConcurrencyConflict(conflict, request.Path);
        }

        profile.DisplayName = dto.DisplayName;
        profile.Version++;
        await repo.SaveAsync(profile);

        response.SetConcurrencyETag(profile.Version);
        return Results.Ok(profile);
    }
}
```

### Use Case 6: Automated Domain Conflict Reconciliation & Merging

Reconcile concurrent updates without throwing exceptions or dropping user intent:

```csharp
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Concurrency.Abstractions;

public sealed class ShoppingCartAggregate : IVersionedEntity
{
    public string CartId { get; init; } = string.Empty;
    public List<string> ItemIds { get; init; } = new();
    public long Version { get; set; }
}

public sealed class ShoppingCartConflictResolver : IConcurrencyConflictResolver<ShoppingCartAggregate>
{
    public ValueTask<ConflictResolution<ShoppingCartAggregate>> ResolveAsync(
        ShoppingCartAggregate proposed,
        ShoppingCartAggregate? currentDatabase,
        ConcurrencyConflict conflict,
        CancellationToken cancellationToken = default)
    {
        if (currentDatabase is null)
        {
            return ValueTask.FromResult(ConflictResolution.Rejected<ShoppingCartAggregate>("Shopping cart was deleted."));
        }

        // Domain 3-Way Merge: Combine items from proposed and database versions
        var mergedItems = proposed.ItemIds.Union(currentDatabase.ItemIds).Distinct().ToList();
        var mergedCart = new ShoppingCartAggregate
        {
            CartId = proposed.CartId,
            ItemIds = mergedItems,
            Version = currentDatabase.Version + 1
        };

        return ValueTask.FromResult(ConflictResolution.Merged(mergedCart, "Items successfully merged with latest database state."));
    }
}
```

---

## 🔌 Configuration & Integrations

### Dependency Injection Registration

Configure the entire concurrency ecosystem in `Program.cs`:

```csharp
using EricksonLopez.Concurrency.AspNetCore.DependencyInjection;
using EricksonLopez.Concurrency.Dapper.DependencyInjection;
using EricksonLopez.Concurrency.DependencyInjection;
using EricksonLopez.Concurrency.Mediator.DependencyInjection;
using EricksonLopez.Concurrency.PostgreSql.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);

// 1. Core Concurrency Engine Configuration
builder.Services.AddEricksonLopezConcurrency(options =>
{
    options.DefaultResolutionStrategy = ConflictResolutionStrategy.Reject;
    options.EnableDiagnostics = true;
    options.RecordDetailedActivityTags = true;
    options.ThrowOnUnresolvedConflict = false;
});

// 2. Register Custom Conflict Resolvers
builder.Services.AddConflictResolver<ShoppingCartAggregate, ShoppingCartConflictResolver>();

// 3. Register Database Dialect Classifiers
builder.Services.AddEricksonLopezConcurrencyPostgreSql();
// or: builder.Services.AddEricksonLopezConcurrencySqlServer();
// or: builder.Services.AddEricksonLopezConcurrencyMySql();
// or: builder.Services.AddEricksonLopezConcurrencyMariaDb();
// or: builder.Services.AddEricksonLopezConcurrencyOracle();
// or: builder.Services.AddEricksonLopezConcurrencySqlite();

// 4. Register Dapper Optimistic Extensions
builder.Services.AddEricksonLopezConcurrencyDapper();

// 5. Register Mediator Concurrency Observability Behavior
builder.Services.AddConcurrencyMediatorBehavior();

// 6. Register ASP.NET Core RFC 7807 Middleware
builder.Services.AddConcurrencyAspNetCore();

var app = builder.Build();

// Enable middleware pipeline handling
app.UseConcurrencyConflictHandling();
```

---

### OpenTelemetry Observability & Metrics

`EricksonLopez.Concurrency` provides built-in instrumentation with zero overhead when unlistened:

- **ActivitySource**: `"EricksonLopez.Concurrency"`
- **Meter**: `"EricksonLopez.Concurrency"`

```csharp
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

builder.Services.AddOpenTelemetry()
    .WithTracing(tracing =>
    {
        tracing.AddSource("EricksonLopez.Concurrency");
    })
    .WithMetrics(metrics =>
    {
        metrics.AddMeter("EricksonLopez.Concurrency");
    });
```

#### Metrics Catalog

| Instrument Name | Type | Description |
|---|---|---|
| `concurrency.conflicts` | Counter | Total number of detected concurrency conflicts |
| `concurrency.successes` | Counter | Total number of successful version checks and CAS updates |
| `concurrency.failures` | Counter | Reserved failure counter (`ConcurrencyDiagnostics.FailuresCounter`; not emitted in v3.0.0) |
| `concurrency.merges` | Counter | Total number of successful domain conflict merges |
| `concurrency.duration` | Histogram | Execution duration of Compare-And-Swap (CAS) state mutations |

---

### Native AOT & Trimming Guarantees

`EricksonLopez.Concurrency` is architected from the ground up for modern ahead-of-time compilation:

1. **Zero Dynamic Code Generation**: No usage of `System.Reflection.Emit`, dynamic proxies, or runtime IL weaving.
2. **Zero Hot-Path Reflection**: Version checking and token comparison operate via static struct member invocations and `ISpanParsable<T>` / `ISpanFormattable` implementations.
3. **Trimming Compatibility**: Full preservation of annotations across all packages with `<IsAotCompatible>true</IsAotCompatible>` and `<EnableTrimAnalyzer>true</EnableTrimAnalyzer>` enabled in build configurations.

---

## 🧪 Testing & Quality

### Mock-Free Testing with `FakeConcurrencyController`

Simulate concurrency conflicts, record invocations, and test error handling deterministically without third-party mocking frameworks:

```csharp
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.Testing;
using Xunit;

public class AccountServiceTests
{
    [Fact]
    public void VerifyVersion_WhenConflictProgrammed_ReturnsConflictDetails()
    {
        // 1. Arrange test double
        var fakeController = new FakeConcurrencyController();
        
        ConcurrencyConflict expectedConflict = new ConcurrencyConflictBuilder()
            .WithEntityId("ACC-101")
            .WithEntityType("CustomerAccount")
            .WithConflictType(ConcurrencyConflictType.VersionMismatch)
            .WithClassification(ConcurrencyConflictClassification.Transient)
            .WithVersions(ExpectedVersion.Specific(1), ActualVersion.From(2))
            .Build();

        fakeController.WithConflictOnNextWrite(expectedConflict);

        // 2. Act
        var account = new CustomerAccount { Id = "ACC-101", Balance = 100m, Version = 1 };
        ConcurrencyConflict? conflict = fakeController.VerifyVersion(
            account, 
            ExpectedVersion.Specific(1), 
            account.Id);

        // 3. Assert
        Assert.NotNull(conflict);
        Assert.Equal(ConcurrencyConflictClassification.Transient, conflict.Classification);
        Assert.Equal(1, fakeController.TotalInvocations);
        Assert.Single(fakeController.VerifyVersionInvocations);
    }
}
```

---

### Stryker.NET Mutation Testing

Mutation testing guarantees that test suites detect behavioral mutations in production code. The CI pipeline enforces a strict **$\ge 95\%$ Mutation Score** (`break: 95`, `low: 98`, `high: 100`):

```bash
# Run mutation tests across packages locally
dotnet stryker --config-file stryker-core-config.json
dotnet stryker --config-file stryker-abstractions-config.json
dotnet stryker --config-file stryker-dapper-config.json
dotnet stryker --config-file stryker-postgresql-config.json
```

| Quality Gate Metric | Standard | Status |
|---|---|---|
| **Branch & Line Code Coverage** | $\ge 95\%$ | **Exceeded (100%)** |
| **Stryker Mutation Testing Score** | $\ge 95\%$ | **Passed (97.49% weighted; 13/13 configs $\ge 95\%$)** |
| **BCL `System.Reflection` Architectural Boundary Rules** | 0 Violations | **Enforced (100%)** |
| **Native AOT & Trim Warnings** | 0 Warnings | **Verified (Clean)** |
| **Total Test Suite Executions** | 100% Pass | **Passed (16 suites, 100% pass on net10.0)** |

---

## ⚡ Performance Benchmarks

> **Environment:** `.NET 10.0.12` (`X64 RyuJIT x86-64-v3`), Linux Ubuntu 24.04.5 LTS, AMD EPYC 7763 3.15 GHz, `BenchmarkDotNet v0.15.8` (measured reports in `benchmarks/results/results/*-report-github.md`).

### Primary Operations Benchmark

| Benchmark Operation | Mean | StdDev | Allocated Memory | Notes |
|---|---:|---:|---:|---|
| `DirectVersionComparison` | **0.1350 ns** | 0.0033 ns | **0 B** | Stack value comparison |
| `CheckerCheckVersion` | **0.5336 ns** | 0.0063 ns | **0 B** | Zero-allocation version verification hot path |
| `ResultConversion` | **3.4445 ns** | 0.0047 ns | **0 B** | Struct `CasResult<T>` to `Result<T>` conversion |
| `CheckerCheckToken` | **22.8653 ns** | 0.1262 ns | **64 B** | Polymorphic `IConcurrencyToken` interface call (boxes 2 struct tokens) |
| `ControllerExecuteCasAsync` | **182.18 ns** | 0.0803 ns | **0 B** | Steady-state pooled lock path |
| `SingleWorkerUncontendedCas` | **201.6 ns** | 0.24 ns | **48 B** | Uncontended single-worker CAS execution |
| `VersionPreconditionMismatchEvaluation` | **238.9 ns** | 3.44 ns | **568 B** | Mismatch detection + `ConcurrencyConflict` enrichment |
| `RejectFatalConflictImmediately` | **106.5 ns** | 1.70 ns | **216 B** | Immediate fatal conflict rejection |
| `ResolveTransientConflictWithMerge` | **115.2 ns** | 0.74 ns | **224 B** | Domain merge conflict resolution |

### Allocation Profile Guarantees

1. **0 Bytes on Version Hot Paths**: `OptimisticConcurrencyChecker.CheckVersion` (`0.5336 ns`) and `ResultConversion` (`3.4445 ns`) execute with strictly **zero heap allocations**.
2. **Polymorphic Token Boxing vs. Generic Path**: Calling `IConcurrencyChecker.CheckToken(IConcurrencyToken, IConcurrencyToken)` boxes struct tokens (`64 B` in `CheckerCheckToken`); use generic `CheckToken<TToken>` when avoiding interface boxing. Conflict mismatches allocate a `ConcurrencyConflict` record for diagnostic enrichment.
3. **Native AOT Ready**: Zero runtime reflection or emit-based code paths across 12 of 13 packages (`EricksonLopez.Concurrency.Dapper` delegates SQL mapping to `Dapper 2.1.x`).

---

## 🌐 Compatibility & Technical Matrix

### Target Frameworks & Native AOT Compatibility

| Package | .NET 10.0 LTS (`net10.0`) | NativeAOT | Trimmable | Notes |
|---|:---:|:---:|:---:|---|
| `EricksonLopez.Concurrency.Abstractions` | ✅ | ✅ | ✅ | Zero external dependencies |
| `EricksonLopez.Concurrency` | ✅ | ✅ | ✅ | Core controller & OTel |
| `EricksonLopez.Concurrency.Testing` | ✅ | ✅ | ✅ | Mock-free test doubles |
| `EricksonLopez.Concurrency.AspNetCore` | ✅ | ✅ | ✅ | Source-generated `ConcurrencyProblemDetailsJsonContext` |
| `EricksonLopez.Concurrency.Dapper` | ✅ | ⚠️ | ⚠️ | Third-party `Dapper 2.1.x` uses `Reflection.Emit` at runtime |
| `EricksonLopez.Concurrency.Mediator` | ✅ | ✅ | ✅ | Use closed-generic `AddConcurrencyMediatorBehavior<TReq, TRes>()` for struct `Result<T>` in AOT |
| `EricksonLopez.Concurrency.Result` | ✅ | ✅ | ✅ | Monadic result mapping |
| `EricksonLopez.Concurrency.PostgreSql` | ✅ | ✅ | ✅ | Npgsql SQLSTATE classifier |
| `EricksonLopez.Concurrency.SqlServer` | ✅ | ✅ | ✅ | Microsoft.Data.SqlClient |
| `EricksonLopez.Concurrency.MySql` | ✅ | ✅ | ✅ | MySqlConnector |
| `EricksonLopez.Concurrency.MariaDb` | ✅ | ✅ | ✅ | MySqlConnector |
| `EricksonLopez.Concurrency.Oracle` | ✅ | ✅ | ✅ | Oracle.ManagedDataAccess.Core |
| `EricksonLopez.Concurrency.Sqlite` | ✅ | ✅ | ✅ | Microsoft.Data.Sqlite |

---

### Database Dialect Feature Matrix

| Database Engine | Native Token Support | Error Codes / SQLSTATE | Conflict Classification | Query Lock Hint Syntax |
|---|---|---|---|---|
| **PostgreSQL** | `XminConcurrencyToken` (`xmin` 32-bit transaction ID) | `40001` (Serialization), `40P01` (Deadlock), `55P03` (Lock Unavailable), `23505` (Unique Violation) | `Transient`, `NonRetryable` | `FOR UPDATE`, `FOR UPDATE NOWAIT`, `FOR UPDATE SKIP LOCKED`, `FOR SHARE`, `FOR NO KEY UPDATE` |
| **SQL Server** | `SqlServerRowVersionToken` (`ROWVERSION` / `TIMESTAMP` 8-byte binary) | `1205` (Deadlock), `3960`/`3961` (Snapshot Conflict), `1222` (Timeout), `2601`/`2627` (Unique Key) | `Transient`, `StaleState` | `WITH (UPDLOCK, ROWLOCK [NOWAIT \| READPAST])` |
| **MySQL** | Custom token / `ConcurrencyVersion` | `1213` (Deadlock), `1205`/`3572` (Lock Timeout/NOWAIT), `1062` (Duplicate Key) | `Transient`, `StaleState` | `FOR UPDATE [NOWAIT \| SKIP LOCKED \| FOR SHARE]` |
| **MariaDB** | Custom token / `ConcurrencyVersion` | `1213` (Deadlock), `1205`/`3572` (Lock Timeout/NOWAIT), `1062` (Duplicate Key) | `Transient`, `StaleState` | `FOR UPDATE [WAIT n \| LOCK IN SHARE MODE]` |
| **Oracle** | `OracleRowScnToken` (`ORA_ROWSCN` 64-bit SCN) | `ORA-00060` (Deadlock), `ORA-00054`/`ORA-30006` (Busy/WAIT), `ORA-08177` (Serialization), `ORA-00001` (Unique) | `Transient`, `StaleState` | `FOR UPDATE [NOWAIT \| WAIT n]` |
| **SQLite** | Custom token / `ConcurrencyVersion` | `SQLITE_BUSY` (5), `SQLITE_LOCKED` (6), `SQLITE_CONSTRAINT` (`19`/`1555`/`2067`/`2579`) | `Transient`, `StaleState` | Database-level lock protocol |

---

### Domain Conflict to HTTP RFC 7807 / RFC 9457 Mapping Matrix

| Conflict Type | Classification | HTTP Status Code | RFC Problem Type | Architectural Action |
|---|---|:---:|---|---|
| `VersionMismatch` | `StaleState` | **409 Conflict** | `https://tools.ietf.org/html/rfc7231#section-6.5.8` | Client state is stale; reload resource and prompt user or re-evaluate |
| `TokenMismatch` | `StaleState` | **409 Conflict** | `https://tools.ietf.org/html/rfc7231#section-6.5.8` | Opaque token mismatched; re-fetch current ETag and retry |
| `StateDeleted` | `NonRetryable` | **404 Not Found** / **409 Conflict** | `https://tools.ietf.org/html/rfc7231#section-6.5.4` | Entity was permanently removed from database; abort mutation |
| `AlreadyExists` | `StaleState` (SQL Server, MySQL, MariaDB, Oracle, SQLite) / `NonRetryable` (PostgreSQL `23505`) | **409 Conflict** | `https://tools.ietf.org/html/rfc7231#section-6.5.8` | Entity already present when expecting `ExpectedVersion.New` |
| `SerializationFailure` | `Transient` | **409 Conflict** / **503 Unavailable** | `https://tools.ietf.org/html/rfc7231#section-6.6.4` | Database concurrency anomaly; execute immediate transaction retry |
| `Deadlock` | `Transient` | **409 Conflict** / **503 Unavailable** | `https://tools.ietf.org/html/rfc7231#section-6.6.4` | Lock cycle detected; retry with exponential backoff and jitter |
| `LockUnavailable` | `Transient` (SQL Server, MySQL, MariaDB, Oracle, SQLite) / `NonRetryable` (PostgreSQL `55P03`) | **409 Conflict** / **503 Unavailable** | `https://tools.ietf.org/html/rfc7231#section-6.6.4` | Row locked by competing transaction (`NOWAIT`); retry or return 409 |
| `Custom` | Configurable | **409 Conflict** | RFC 7807 extensible | User-defined domain conflict handling |

---

> **Target Framework & Lifecycle Policy**: Pure `.NET 10` (`net10.0` Modern LTS) runtime floor with zero legacy polyfills and Native AOT & trimming compliance (`12/13` Full, `Dapper` Partial/`Reflection.Emit`).

## 🏛️ Architecture & Design Principles

### Component Architecture

```mermaid
flowchart TD
    subgraph ClientLayer ["Application & Ingress Layer"]
        API["ASP.NET Core Web API / Minimal APIs"]
        HttpExt["ConcurrencyHttpExtensions & ETag Middleware"]
        Med["EricksonLopez.Mediator Pipeline"]
    end

    subgraph CoreAbstractions ["Abstractions & Core"]
        Abs["EricksonLopez.Concurrency.Abstractions"]
        Core["EricksonLopez.Concurrency"]
        Structs["Zero-Allocation Structs (ConcurrencyVersion, ExpectedVersion, ConcurrencyToken)"]
        Controller["IConcurrencyController / ConcurrencyController"]
        Checker["IConcurrencyChecker / OptimisticConcurrencyChecker"]
    end

    subgraph IntegrationLayer ["Integration & Infrastructure Layer"]
        DapperPkg["EricksonLopez.Concurrency.Dapper"]
        ResultPkg["EricksonLopez.Concurrency.Result"]
        MediatorPkg["EricksonLopez.Concurrency.Mediator"]
        TestingPkg["EricksonLopez.Concurrency.Testing (FakeConcurrencyController)"]
        AspNetCorePkg["EricksonLopez.Concurrency.AspNetCore (ProblemDetails Middleware)"]
    end

    subgraph DialectLayer ["Database Dialects Layer"]
        Pg["PostgreSql (xmin / 40001, 40P01)"]
        SqlServ["SqlServer (ROWVERSION / 1205, 3960)"]
        MySql["MySql (1213, 1205)"]
        MariaDb["MariaDb (1213, WAIT n)"]
        Ora["Oracle (ORA_ROWSCN / ORA-00060)"]
        Sqlite["Sqlite (SQLITE_BUSY)"]
    end

    subgraph DiagnosticsLayer ["Observability & Telemetry"]
        OTel["OpenTelemetry ActivitySource & Meter (concurrency.conflicts, duration)"]
    end

    API --> HttpExt
    HttpExt --> AspNetCorePkg
    API --> Med
    Med --> MediatorPkg
    MediatorPkg --> Core
    MediatorPkg --> Abs
    AspNetCorePkg --> Abs
    TestingPkg --> Abs
    Core --> Abs
    Controller --> Checker
    Checker --> Structs
    ResultPkg --> Abs
    DapperPkg --> Core
    DapperPkg --> Abs
    Pg --> Abs
    SqlServ --> Abs
    MySql --> Abs
    MariaDb --> Abs
    Ora --> Abs
    Sqlite --> Abs
    Core --> DiagnosticsLayer
```

---

### In-Memory CAS State Machine

```mermaid
stateDiagram-v2
    [*] --> InitialState : "Entity loaded with Version = N"
    InitialState --> VerifyCondition : "ExecuteCasAsync(ExpectedVersion)"
    
    VerifyCondition --> CheckMatch : "ExpectedVersion.Matches(N)?"
    
    state CheckMatch <<choice>>
    CheckMatch --> MutateState : "true (Match)"
    CheckMatch --> ConflictDetected : "false (Mismatch)"
    
    MutateState --> ApplyDelegate : "mutate(entity, ct)"
    ApplyDelegate --> IncrementVersion : "Version = N.Next() (N + 1 checked)"
    IncrementVersion --> CasSuccess : "CasResult.Succeeded(mutated, N + 1)"
    CasSuccess --> [*]
    
    ConflictDetected --> BuildConflict : "ConcurrencyConflict.VersionMismatch"
    BuildConflict --> RecordMetrics : "ConcurrencyDiagnostics.RecordConflict()"
    RecordMetrics --> CasConflict : "CasResult.Conflicted(conflict)"
    CasConflict --> [*]
```

---

### Architectural Demarcation: Concurrency vs Resilience (ADR-001)

Per Architectural Decision Record **ADR-001**, `EricksonLopez.Concurrency` maintains a strict boundary separation from outer retry policies:

```mermaid
flowchart LR
    A["Write Operation"] --> B{"Conflict Detected?"}
    B -- "No" --> C["Success: State Persisted"]
    B -- "Yes" --> D["EricksonLopez.Concurrency"]
    
    subgraph ConcurrencyScope ["Scope: EricksonLopez.Concurrency"]
        D --> E["Classify Conflict"]
        E --> F1["Transient: Deadlock 40P01 / 1205"]
        E --> F2["StaleState: Version Mismatch"]
        E --> F3["NonRetryable: Entity Deleted"]
        F1 --> G1["Return ConcurrencyConflict / Error"]
        F2 --> G2["Return ConcurrencyConflict / Error"]
        F3 --> G3["Return ConcurrencyConflict / Error"]
    end
    
    subgraph ResilienceScope ["Scope: Outer Resilience / Policy Engine"]
        G1 --> H1["Transactional Retry with Exponential Backoff and Jitter"]
        G2 --> H2["Reload State from DB and Reapply Domain Invariant"]
        G3 --> H3["Notify Client: HTTP 404 / 409 / 412"]
    end
```

### Distributed OCC, CAS & Fencing Guarantees

`EricksonLopez.Concurrency` enforces optimistic conflict detection and single-process CAS without claiming cross-node distributed locks (`ADR-002` -> `EricksonLopez.DistributedLock`) or retry policies (`ADR-001` -> `EricksonLopez.Resilience`):

| Dimension | Contractual Guarantee & Physical Boundary |
|---|---|
| **(a) Preconditions** | Explicit `ExpectedVersion` (`Specific(v)`, `New`, `Exists`, or `Any`; `default(ExpectedVersion)` is `Specific(0)` and `ExecuteOptimisticAsync` rejects `ExpectedVersion.Any`), non-whitespace `entityId`, validated ASCII SQL identifiers in `OptimisticUpdateBuilder`, and non-reentrant `ExecuteCasAsync` per `entityId`. |
| **(b) Consistency Boundary** | **Database (`Dapper`)**: Single-statement conditional `UPDATE ... WHERE id = @Id AND version = @ExpectedVersion` within one ACID row lock (`rowsAffected == 1` commits; `0` returns conflict; `< 0` or `> 1` throws). **In-Memory CAS**: Process-local mutual exclusion per `entityId` via striped `RefCountedLock` (`SemaphoreSlim(1, 1)`). |
| **(c) Failure Model** | Operational conflicts (`VersionMismatch`, `TokenMismatch`, `Deadlock`, `SerializationFailure`) return `bool` + `out ConcurrencyConflict?`, `CasResult<T>`, or `Result<T>` (`ErrorType.Conflict`), while guard/reentrancy/multi-row faults fail fast with exceptions. |
| **(d) Temporal & Monotonic Semantics** | `ConcurrencyVersion.Next()` enforces `checked(Value + 1)` (`OverflowException` on overflow); `DefaultMaxAcquisitionTimeout` (`10s`) and `DefaultMaxExecutionTimeout` (`30s`) bound waits/mutations while preserving caller cancellation (`OperationCanceledException`). |
| **(e) Safety & Liveness** | **Safety**: At most one writer commits for a given `ExpectedVersion` under DB ACID row locks or single-process CAS; stale writers fail deterministically (`409 Conflict`). **Liveness**: Striped lock pooling (`MaxPooledLocks = 4096`), reference-counted disposal (`_disposeCtsRefCount`), and dialect `Transient` classifiers prevent bottlenecks and enable safe outer backoff retries. |

See [`docs/architecture.md`](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/docs/architecture.md) for full details.

---

## 🛡️ Best Practices & Anti-Patterns

| Scenario | ❌ Avoid | ✅ Recommended |
|---|---|---|
| **Database Updates** | Issuing a preceding `SELECT version` followed by an `UPDATE` (TOCTOU race hazard) | Using `ExecuteOptimisticAsync` to perform atomic conditional updates (`WHERE version = @ExpectedVersion`) |
| **Control Flow** | Throwing `ConcurrencyException` across internal domain service layers | Returning monadic `Result` or `CasResult<T>` and mapping explicitly at boundaries |
| **REST Preconditions** | Updating resources without validating incoming `If-Match` / `ETag` headers | Validating `request.GetExpectedConcurrencyVersion()` and returning HTTP 412 / 409 |
| **Struct Initialization** | Relying on `default(ExpectedVersion)` expecting "Any" version | Explicitly using `ExpectedVersion.Any`, `ExpectedVersion.New`, or `ExpectedVersion.Specific(v)` |
| **High-Throughput Closures** | Lambda closures capturing outer variables in CAS loops | Passing state explicitly and using static lambdas to eliminate closure heap allocations |
| **Transient Retries** | Retrying immediately in tight loops without backoff or jitter on deadlocks | Using exponential backoff with full jitter for conflicts classified as `Transient` |
| **Custom Merging** | Silently overwriting fields without reconciling domain state changes | Implementing `IConcurrencyConflictResolver<T>` with `ConflictResolution.Merged` |
| **Version Arithmetic** | Unchecked version increments (`version++` in unchecked context) | Using `ConcurrencyVersion.Next()` which enforces safe `checked` overflow protection |
| **Memory Allocation** | Wrapping version numbers in heap-allocated reference classes | Using `ConcurrencyVersion`, `ExpectedVersion`, and `ConcurrencyToken` structs |

---

## ⚠️ Troubleshooting & Common Pitfalls

> [!CAUTION]
> Concurrency anomalies cause silent data corruption if errors are ignored or swallowed. Always inspect the classified `ConcurrencyConflictType` and `ConcurrencyConflictClassification`.

### 1. Unchecked Arithmetic Overflow in Long-Lived Entities
- **Symptom**: In extreme high-throughput entities, incrementing `long.MaxValue` silently overflows to negative numbers, causing corrupted version comparison evaluations.
- **Cause**: Manual `version++` arithmetic in an unchecked C# context.
- **Remediation**: Always use `ConcurrencyVersion.Next()` which enforces `checked(Value + 1)` and throws `OverflowException` instead of silently overflowing.

### 2. Unquoted or Stripped ETag Header Values in HTTP Clients
- **Symptom**: `GetExpectedConcurrencyVersion()` returns `null` or fails to match the expected version despite headers being sent.
- **Cause**: Intermediary HTTP proxies, CDNs, or client libraries stripping surrounding quotes from ETag strings (e.g. `If-Match: 1` vs `If-Match: "1"`).
- **Remediation**: `ConcurrencyHttpExtensions` automatically sanitizes, unquotes, and trims enclosing double quotes and weak prefixes (`W/"..."`) from ETag strings.

### 3. Immediate Tight-Loop Retries on Deadlocks (Retry Storms)
- **Symptom**: Database connection pools exhaust and CPU spikes when concurrent transactions conflict.
- **Cause**: Retrying immediately in a `while` loop without exponential backoff and jitter upon receiving a `Transient` deadlock conflict (`40P01` / `1205`).
- **Remediation**: Integrate outer retry policies (e.g. Polly or `EricksonLopez.Resilience`) configured with exponential backoff and full jitter.

### 4. Unexpected Mismatch when Using `default(ExpectedVersion)`
- **Symptom**: New entities fail verification with an unexpected version mismatch error comparing against version 0.
- **Cause**: `default(ExpectedVersion)` evaluates to `ExpectedVersionKind.Specific` with version `0`. It does **not** default to `ExpectedVersion.Any`.
- **Remediation**: Use `ExpectedVersion.Any` when bypassing version checks, or `ExpectedVersion.New` when asserting that an entity must not yet exist.

### 5. Direct Class Instantiation Instead of Struct Semantics
- **Symptom**: High Gen 0 GC collection counts and allocation spikes in high-throughput message processing loops.
- **Cause**: Boxing structs or introducing custom reference classes for version tracking.
- **Remediation**: Retain `readonly record struct` value types and pass `ExpectedVersion` by value across service boundaries.

### 6. Swallowing Transient Database Exceptions
- **Symptom**: Database deadlocks appear as generic internal server errors (HTTP 500) rather than retryable conflicts.
- **Cause**: Catching generic `DbException` without running dialect classification.
- **Remediation**: Invoke the static database dialect classifier (`PostgreSqlConcurrencyErrorClassifier.ToConcurrencyConflict`, `SqlServerErrorClassifier.ToConcurrencyConflict`, etc.) in your persistence boundary `catch` blocks to map engine codes to structured `ConcurrencyConflict` models.

---

## 🌐 Part of the EricksonLopez Ecosystem

- 🧱 [**EricksonLopez.SharedKernel**](https://github.com/ericksonlopezf/dotnet-shared-kernel) — Foundational Domain Primitives, Specifications, and Domain Events.
- ⚡ [**EricksonLopez.Result**](https://github.com/ericksonlopezf/dotnet-result) — High-Performance Struct-Based Result Pattern & Railway-Oriented Programming.
- 🔍 [**EricksonLopez.Specification**](https://github.com/ericksonlopezf/dotnet-specification) — Composable, AOT-First Specification Pattern.
- 📬 [**EricksonLopez.Mediator**](https://github.com/ericksonlopezf/dotnet-mediator) — Zero-Allocation CQRS Mediator & Pipeline Engine.
- 🔒 **EricksonLopez.Concurrency** — Optimistic Concurrency Control, CAS & State Synchronization.
- 🛡️ [**EricksonLopez.Idempotency**](https://github.com/ericksonlopezf/dotnet-idempotency) — Distributed Idempotency & Duplicate Request Prevention.
- 🔐 [**EricksonLopez.DistributedLock**](https://github.com/ericksonlopezf/dotnet-distributedlock) — Distributed Advisory Locks, Leases & Monotonic Fencing Tokens (`ADR-061`).
- 💼 [**EricksonLopez.Transaction**](https://github.com/ericksonlopezf/dotnet-transaction) — Transaction Coordination & Unit of Work.
- 🏢 [**EricksonLopez.MultiTenancy**](https://github.com/ericksonlopezf/dotnet-multitenancy) — Multi-Tenant Isolation, PostgreSQL RLS & Context Resolution.

Explore the complete ecosystem at [https://ericksonlopez.dev](https://ericksonlopez.dev).

---

## 🤝 Contributing

We welcome contributions! To build and test the solution locally:

### Prerequisites
- [.NET 10.0 SDK](https://dotnet.microsoft.com/download)
- Git CLI

### Development Workflow

```bash
# 1. Clone the repository
git clone https://github.com/ericksonlopezf/dotnet-concurrency.git
cd dotnet-concurrency

# 2. Restore and build solution
dotnet build EricksonLopez.Concurrency.slnx --configuration Release

# 3. Run entire test suite across all 16 test projects
dotnet test EricksonLopez.Concurrency.slnx --configuration Release

# 4. Run mutation testing quality gate
dotnet tool install -g dotnet-stryker
dotnet stryker --config-file stryker-core-config.json

# 5. Run performance benchmarks
dotnet run --project benchmarks/EricksonLopez.Concurrency.Benchmarks -c Release --framework net10.0
```

Please review our community and governance guidelines:
- [Contributing Guide](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/CONTRIBUTING.md)
- [Code of Conduct](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/CODE_OF_CONDUCT.md)
- [Security Policy](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/SECURITY.md)
- [Support Policy](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/SUPPORT.md)

---

## 📄 License

Distributed under the [MIT License](https://github.com/ericksonlopezf/dotnet-concurrency/blob/main/LICENSE). Copyright © 2026 Erickson Lopez.
