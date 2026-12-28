# SQLite Concurrency Integration Guide

## Overview

The `EricksonLopez.Concurrency.Sqlite` package provides lightweight SQLite file database concurrency handling, lock contention detection, and SQLite error code classification using `Microsoft.Data.Sqlite`.

---

## 1. SQLite Concurrency Characteristics

SQLite is a serverless, file-backed database engine. Write operations lock the entire database file (unless WAL mode is enabled).

Lock contention manifests primarily as `SQLITE_BUSY` (another process is holding a lock) or `SQLITE_LOCKED` (another thread within the same process is holding a lock).

---

## 2. SQLite Error Classification

`SqliteConcurrencyErrorClassifier` maps SQLite extended result codes:

| Result Code | Name | Classification |
|---|---|---|
| `5` | `SQLITE_BUSY` | `LockUnavailable` (`Transient`) |
| `6` | `SQLITE_LOCKED` | `LockUnavailable` (`Transient`) |
| `19`, `1555`, `2067`, `2579` | `SQLITE_CONSTRAINT` *(Uniqueness)* | `AlreadyExists` (`StaleState`) |

---

## 3. Dependency Injection

```csharp
// Optional composition-root marker (SqliteConcurrencyErrorClassifier is stateless/static)
builder.Services.AddEricksonLopezConcurrencySqlite();
```
