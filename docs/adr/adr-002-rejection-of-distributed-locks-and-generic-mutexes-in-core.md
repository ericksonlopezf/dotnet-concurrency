# ADR-002: Rejection of Distributed Locks and Generic Mutexes in Core

## Status
Accepted (Clarified by [`ADR-013`](./adr-013-in-memory-striped-lock-pooling-and-reentrancy-guards.md) for in-process striped `SemaphoreSlim` pooling)

## Date
2026-08-15

- **Component**: `EricksonLopez.Concurrency`

## Context
Network-coordinated distributed locks (e.g. Redis Redlock, Consul mutexes, database advisory locks -- handled separately by `EricksonLopez.DistributedLock`) introduce external network dependencies, lease expiration hazards, and high latency when embedded inside an optimistic concurrency core.

## Decision
Exclude network-coordinated distributed locks and generic cross-node mutex wrappers from `EricksonLopez.Concurrency`. Concurrency control in this framework is optimistic-first (`ConcurrencyToken`, `RowVersion`, `ETag`) with optional bounded in-process key-striped synchronization (`ConcurrencyController` / `RefCountedLock` governed by [`ADR-013`](./adr-013-in-memory-striped-lock-pooling-and-reentrancy-guards.md)) for local single-node contention serialization.

## Consequences
Ultra-high throughput, predictable execution paths, and zero external cluster lock dependencies in core optimistic concurrency workflows.

## Compliance & Invariants
- **Native AOT Compatible**: Yes
- **Zero Heap Allocations in Hot Path**: Yes (`ConcurrencyToken` / `ExpectedVersion` value structs; pooled `RefCountedLock` handles per `ADR-013`)
- **Thread Safety Guaranteed**: Yes
