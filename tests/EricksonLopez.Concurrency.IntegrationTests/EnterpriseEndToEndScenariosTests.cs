// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics.Metrics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using Dapper;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.AspNetCore.DependencyInjection;
using EricksonLopez.Concurrency.AspNetCore.Extensions;
using EricksonLopez.Concurrency.AspNetCore.Models;
using EricksonLopez.Concurrency.Controllers;
using EricksonLopez.Concurrency.Dapper;
using EricksonLopez.Concurrency.Dapper.DependencyInjection;
using EricksonLopez.Concurrency.DependencyInjection;
using EricksonLopez.Concurrency.Diagnostics;
using EricksonLopez.Concurrency.Mediator;
using EricksonLopez.Concurrency.Mediator.DependencyInjection;
using EricksonLopez.Concurrency.Oracle;
using EricksonLopez.Concurrency.PostgreSql;
using EricksonLopez.Concurrency.Resolvers;
using EricksonLopez.Concurrency.Result;
using EricksonLopez.Concurrency.Sqlite;
using EricksonLopez.Concurrency.SqlServer;
using EricksonLopez.Mediator;
using EricksonLopez.Result;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace EricksonLopez.Concurrency.IntegrationTests;

/// <summary>
/// Enterprise end-to-end adversarial and mathematical invariant verification scenarios (Phase 21 / Section 25 and Section 22.1.2).
/// </summary>
public sealed partial class EnterpriseEndToEndScenariosTests
{
    private sealed class InventorySku : IMutableVersionedEntity
    {
        public string Id { get; init; } = string.Empty;
        public int AvailableUnits { get; set; }
        public long Version { get; set; }
    }

    private sealed class LedgerAccount : IMutableVersionedEntity
    {
        public string Id { get; init; } = string.Empty;
        public decimal Balance { get; set; }
        public long Version { get; set; }
    }

    private sealed class TenantOrder : IMutableVersionedEntity
    {
        public string TenantId { get; init; } = string.Empty;
        public string Id { get; init; } = string.Empty;
        public decimal Amount { get; set; }
        public long Version { get; set; }
    }

    private sealed record OrderDto(string Id, decimal Total, long Version) : IVersionedEntity;

    private sealed class OrderMutableState : IMutableVersionedEntity
    {
        public string Id { get; init; } = string.Empty;
        public decimal Total { get; set; }
        public long Version { get; set; }
    }

    private sealed record UpdateOrderPayload(decimal NewTotal);

    private sealed record UpdateOrderCommand(string OrderId, decimal NewTotal, ExpectedVersion ExpectedVersion)
        : IRequest<Result<OrderDto>>, IConcurrencyAwareRequest<Result<OrderDto>>
    {
        ExpectedVersion? IConcurrencyAwareRequest.ExpectedVersion => ExpectedVersion;
        public IConcurrencyToken? ConcurrencyToken => null;
    }

    private readonly struct UpdateOrderNext(
        UpdateOrderCommand command,
        IConcurrencyController controller,
        OrderMutableState sharedOrder,
        TaskCompletionSource? enterGate,
        TaskCompletionSource? releaseGate) : INext<Result<OrderDto>>
    {
        public async ValueTask<Result<OrderDto>> InvokeAsync()
        {
            TaskCompletionSource? enter = enterGate;
            TaskCompletionSource? release = releaseGate;
            decimal targetTotal = command.NewTotal;

            CasResult<OrderMutableState> cas = await controller.ExecuteCasAsync(
                sharedOrder,
                command.ExpectedVersion,
                command.OrderId,
                async (state, _) =>
                {
                    if (enter is not null && enter.TrySetResult() && release is not null)
                    {
                        await release.Task.ConfigureAwait(false);
                    }

                    state.Total = targetTotal;
                    return state;
                }).ConfigureAwait(false);

            if (cas.IsConflict)
            {
                throw new ConcurrencyException(cas.Conflict!);
            }

            return EricksonLopez.Result.Result.Success(
                new OrderDto(cas.Entity!.Id, cas.Entity.Total, cas.NewVersion!.Value.Value));
        }
    }

    private static int GetActiveLockCount(ConcurrencyController controller) =>
        (int)typeof(ConcurrencyController)
            .GetProperty("ActiveLockCount", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .GetValue(controller)!;

    private static int? GetLockRefCount(ConcurrencyController controller, string entityId) =>
        (int?)typeof(ConcurrencyController)
            .GetMethod("GetLockRefCount", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(controller, [entityId]);

    private sealed class TokenAwareDocument : IConcurrencyAware
    {
        public string Id { get; init; } = string.Empty;
        public IConcurrencyToken? ConcurrencyToken { get; set; }
    }

    private static string CreateCompositeTenantKey(string tenantId, string entityId) =>
        string.Create(CultureInfo.InvariantCulture, $"{tenantId.Length}:{tenantId}:{entityId}");

    [Fact]
    public async Task E2eA_HighContentionInventoryReservation_100Racers25Units_ExactConservationAndVersionMonotonicity()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"conc-e2e-a-{Guid.NewGuid():N}.db");
        string connStr = $"Data Source={dbPath};Pooling=False";

        try
        {
            await using (var setupConn = new SqliteConnection(connStr))
            {
                await setupConn.OpenAsync();
                await setupConn.ExecuteAsync("""
                    PRAGMA journal_mode=WAL;
                    CREATE TABLE inventory_skus (
                        id TEXT PRIMARY KEY,
                        available_units INTEGER NOT NULL CHECK(available_units >= 0),
                        version INTEGER NOT NULL
                    );
                    INSERT INTO inventory_skus (id, available_units, version) VALUES ('SKU-H200', 25, 1);
                    """);
            }

            using var controller = new ConcurrencyController();
            string updateSql = OptimisticUpdateBuilder.BuildVersionedUpdate(
                tableName: "inventory_skus",
                setClauses: "available_units = @NewUnits");

            const int racerCount = 100;
            var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var outcomes = new ConcurrentBag<EricksonLopez.Result.Result>();

            Task[] tasks = Enumerable.Range(0, racerCount).Select(_ => Task.Run(async () =>
            {
                await startGate.Task;

                // Single-wave high-contention optimistic reservation attempt with bounded reload when version conflicts occur
                for (int attempt = 0; attempt < 8; attempt++)
                {
                    await using var conn = new SqliteConnection(connStr);
                    await conn.OpenAsync();
                    await conn.ExecuteAsync("PRAGMA busy_timeout = 5000;");

                    (int available, long version) = await conn.QuerySingleAsync<(int, long)>(
                        "SELECT available_units, version FROM inventory_skus WHERE id = @Id",
                        new { Id = "SKU-H200" });

                    if (available <= 0)
                    {
                        outcomes.Add(EricksonLopez.Result.Result.Failure(
                            Error.Conflict("Inventory.OutOfStock", "No units remaining.")));
                        return;
                    }

                    var snapshot = new InventorySku { Id = "SKU-H200", AvailableUnits = available, Version = version };
                    CasResult<InventorySku> cas = await controller.ExecuteCasAsync(
                        snapshot,
                        ExpectedVersion.Specific(version),
                        snapshot.Id,
                        static (sku, _) =>
                        {
                            sku.AvailableUnits -= 1;
                            return ValueTask.FromResult(sku);
                        });

                    if (cas.IsConflict)
                    {
                        outcomes.Add(cas.Conflict.ToResult());
                        return;
                    }

                    ConcurrencyConflict? dbConflict = await conn.ExecuteOptimisticAsync(
                        updateSql,
                        new { Id = "SKU-H200", NewUnits = cas.Entity!.AvailableUnits, ExpectedVersion = version },
                        ExpectedVersion.Specific(version),
                        "SKU-H200",
                        nameof(InventorySku));

                    if (dbConflict is null)
                    {
                        outcomes.Add(dbConflict.ToResult());
                        return;
                    }

                    if (attempt == 7)
                    {
                        outcomes.Add(dbConflict.ToResult());
                        return;
                    }
                }
            })).ToArray();

            startGate.TrySetResult();
            await Task.WhenAll(tasks);

            await using var verifyConn = new SqliteConnection(connStr);
            await verifyConn.OpenAsync();
            (int finalAvailable, long finalVersion) = await verifyConn.QuerySingleAsync<(int, long)>(
                "SELECT available_units, version FROM inventory_skus WHERE id = 'SKU-H200'");

            int confirmedReservations = outcomes.Count(r => r.IsSuccess);
            int rejectedReservations = outcomes.Count(r => r.IsFailure);

            outcomes.Should().HaveCount(racerCount);
            finalAvailable.Should().BeGreaterThanOrEqualTo(0);
            confirmedReservations.Should().BeInRange(1, 25);
            (finalAvailable + confirmedReservations).Should().Be(25);
            finalVersion.Should().Be(1 + confirmedReservations);
            rejectedReservations.Should().Be(racerCount - confirmedReservations);
            GetActiveLockCount(controller).Should().Be(0);
        }
        finally
        {
            if (File.Exists(dbPath))
            {
                try { File.Delete(dbPath); } catch { /* best-effort temp cleanup */ }
            }
        }
    }

    [Fact]
    public async Task E2eB_FinancialGeneralLedger_32Workers_RefreshAndRetryAndSqlClassifier_ExactDecimalConservation()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"conc-e2e-b-{Guid.NewGuid():N}.db");
        string connStr = $"Data Source={dbPath};Pooling=False";
        const string accountId = "GL-1000-CASH-E2EB";

        int mergeMetricsCount = 0;
        using var meterListener = new MeterListener();
        meterListener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name == ConcurrencyDiagnostics.SourceName && instrument.Name == "concurrency.merges")
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        meterListener.SetMeasurementEventCallback<long>((_, measurement, tags, _) =>
        {
            foreach (KeyValuePair<string, object?> tag in tags)
            {
                if (tag.Key == "concurrency.entity_type" && string.Equals(tag.Value?.ToString(), nameof(LedgerAccount), StringComparison.Ordinal))
                {
                    Interlocked.Add(ref mergeMetricsCount, (int)measurement);
                }
            }
        });
        meterListener.Start();

        try
        {
            await using (var setupConn = new SqliteConnection(connStr))
            {
                await setupConn.OpenAsync();
                await setupConn.ExecuteAsync("""
                    PRAGMA journal_mode=WAL;
                    CREATE TABLE ledger_accounts (
                        id TEXT PRIMARY KEY,
                        balance_cents INTEGER NOT NULL,
                        version INTEGER NOT NULL
                    );
                    INSERT INTO ledger_accounts (id, balance_cents, version) VALUES ('GL-1000-CASH-E2EB', 1000000, 1);
                    """);
            }

            // Invariant 2: NonRetryable and Fatal conflicts short-circuit with 0 refresh calls
            int forbiddenRefreshCalls = 0;
            var nonRetryableProbe = new RefreshAndRetryConflictResolver<LedgerAccount>(
                refreshDelegate: (_, _) =>
                {
                    Interlocked.Increment(ref forbiddenRefreshCalls);
                    return ValueTask.FromResult<LedgerAccount?>(new LedgerAccount { Id = accountId, Balance = 1m, Version = 2 });
                });

            ConflictResolution<LedgerAccount> nonRetryableOutcome = await nonRetryableProbe.ResolveAsync(
                new LedgerAccount { Id = accountId, Balance = 50m, Version = 1 },
                null,
                ConcurrencyConflict.Deleted(accountId, nameof(LedgerAccount)));

            nonRetryableOutcome.IsResolved.Should().BeFalse();
            forbiddenRefreshCalls.Should().Be(0);

            string updateSql = OptimisticUpdateBuilder.BuildVersionedUpdate(
                tableName: "ledger_accounts",
                setClauses: "balance_cents = @BalanceCents");

            const int workerCount = 32;
            decimal[] workerDeltas = Enumerable.Range(0, workerCount)
                .Select(i => i % 2 == 0 ? 125.50m : -75.25m)
                .ToArray();

            int resolverReconciliations = 0;
            var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var appliedDeltas = new ConcurrentBag<decimal>();

            Task[] workers = Enumerable.Range(0, workerCount).Select(i => Task.Run(async () =>
            {
                decimal delta = workerDeltas[i];
                await startGate.Task;

                await using var conn = new SqliteConnection(connStr);
                await conn.OpenAsync();
                await conn.ExecuteAsync("PRAGMA busy_timeout = 5000;");

                (long initialCents, long initialVersion) = await conn.QuerySingleAsync<(long, long)>(
                    "SELECT balance_cents, version FROM ledger_accounts WHERE id = @Id",
                    new { Id = accountId });

                var currentCandidate = new LedgerAccount
                {
                    Id = accountId,
                    Balance = initialCents / 100m + delta,
                    Version = initialVersion
                };

                var resolver = new RefreshAndRetryConflictResolver<LedgerAccount>(
                    refreshDelegate: async (id, _) =>
                    {
                        (long cents, long ver) = await conn.QuerySingleAsync<(long, long)>(
                            "SELECT balance_cents, version FROM ledger_accounts WHERE id = @Id",
                            new { Id = id });
                        return new LedgerAccount { Id = id, Balance = cents / 100m, Version = ver };
                    },
                    reapplyDelegate: (_, fresh) => new LedgerAccount
                    {
                        Id = fresh.Id,
                        Balance = fresh.Balance + delta,
                        Version = fresh.Version
                    },
                    maxRetries: 5);

                for (int persistAttempt = 0; persistAttempt < 40; persistAttempt++)
                {
                    ConcurrencyConflict? conflict = null;
                    await using System.Data.Common.DbTransaction tx = await conn.BeginTransactionAsync();
                    try
                    {
                        long targetCents = (long)decimal.Round(currentCandidate.Balance * 100m, 0, MidpointRounding.AwayFromZero);
                        conflict = await conn.ExecuteOptimisticAsync(
                            updateSql,
                            new { Id = accountId, BalanceCents = targetCents, ExpectedVersion = currentCandidate.Version },
                            ExpectedVersion.Specific(currentCandidate.Version),
                            accountId,
                            nameof(LedgerAccount),
                            transaction: tx);

                        if (conflict is null)
                        {
                            tx.Commit();
                            appliedDeltas.Add(delta);
                            return;
                        }

                        tx.Rollback();
                    }
                    catch (SqliteException ex) when (SqliteConcurrencyErrorClassifier.IsTransient(ex))
                    {
                        try { tx.Rollback(); } catch { /* already rolled back */ }
                        conflict = SqliteConcurrencyErrorClassifier.ToConcurrencyConflict(ex, accountId, nameof(LedgerAccount));
                    }

                    ConflictResolution<LedgerAccount> resolution = await resolver.ResolveAsync(currentCandidate, null, conflict!);
                    if (!resolution.IsResolved)
                    {
                        return;
                    }

                    Interlocked.Increment(ref resolverReconciliations);
                    currentCandidate = resolution.ResolvedEntity!;
                }
            })).ToArray();

            startGate.TrySetResult();
            await Task.WhenAll(workers);

            await using var verifyConn = new SqliteConnection(connStr);
            await verifyConn.OpenAsync();
            (long finalCents, long finalVersion) = await verifyConn.QuerySingleAsync<(long, long)>(
                "SELECT balance_cents, version FROM ledger_accounts WHERE id = @Id",
                new { Id = accountId });

            decimal finalBalance = finalCents / 100m;
            decimal expectedBalance = 10_000.00m + appliedDeltas.Sum();

            appliedDeltas.Count.Should().Be(workerCount);
            finalBalance.Should().Be(expectedBalance);
            finalVersion.Should().Be(1 + appliedDeltas.Count);
            resolverReconciliations.Should().BeGreaterThan(0);
            mergeMetricsCount.Should().Be(resolverReconciliations);
        }
        finally
        {
            if (File.Exists(dbPath))
            {
                try { File.Delete(dbPath); } catch { /* best-effort temp cleanup */ }
            }
        }
    }

    [Fact]
    public async Task E2eC_MultiTenantErpStrictIsolation_AmbiguousTenantIdPairs_ZeroCollisionAndCrossTenantDataProtection()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"conc-e2e-c-{Guid.NewGuid():N}.db");
        string connStr = $"Data Source={dbPath};Pooling=False";

        try
        {
            using var controller = new ConcurrencyController();

            // 1. Ambiguous prefix pair ("org_a", "1") vs ("org", "a_1") must NEVER collide in RefCountedLock
            string keyA = CreateCompositeTenantKey("org_a", "1");
            string keyB = CreateCompositeTenantKey("org", "a_1");
            keyA.Should().NotBe(keyB);

            var enteredA = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var releaseA = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var entityA = new TenantOrder { TenantId = "org_a", Id = "1", Amount = 100m, Version = 1 };
            var entityB = new TenantOrder { TenantId = "org", Id = "a_1", Amount = 200m, Version = 1 };

            Task<CasResult<TenantOrder>> slowTaskA = controller.ExecuteCasAsync(
                entityA,
                ExpectedVersion.Specific(1),
                keyA,
                async (ord, _) =>
                {
                    enteredA.TrySetResult();
                    await releaseA.Task;
                    ord.Amount += 50m;
                    return ord;
                }).AsTask();

            await enteredA.Task;
            GetLockRefCount(controller, keyA).Should().Be(1);

            // While ("org_a", "1") is blocked inside mutate, ("org", "a_1") must complete immediately without waiting
            CasResult<TenantOrder> fastResultB = await controller.ExecuteCasAsync(
                entityB,
                ExpectedVersion.Specific(1),
                keyB,
                static (ord, _) =>
                {
                    ord.Amount += 25m;
                    return ValueTask.FromResult(ord);
                });

            fastResultB.IsSuccess.Should().BeTrue();
            releaseA.TrySetResult();
            (await slowTaskA).IsSuccess.Should().BeTrue();

            // 2. 10 tenants operating concurrently on identical local IDs ("ORDER-0001", "INVOICE-2026-01") in SQLite
            string[] tenants = Enumerable.Range(1, 10).Select(n => $"tenant-{n:00}").ToArray();
            string[] localIds = ["ORDER-0001", "INVOICE-2026-01"];

            await using (var setupConn = new SqliteConnection(connStr))
            {
                await setupConn.OpenAsync();
                await setupConn.ExecuteAsync("""
                    PRAGMA journal_mode=WAL;
                    CREATE TABLE tenant_orders (
                        tenant_id TEXT NOT NULL,
                        id TEXT NOT NULL,
                        amount REAL NOT NULL,
                        version INTEGER NOT NULL,
                        PRIMARY KEY (tenant_id, id)
                    );
                    """);

                foreach (string t in tenants)
                {
                    foreach (string id in localIds)
                    {
                        await setupConn.ExecuteAsync(
                            "INSERT INTO tenant_orders (tenant_id, id, amount, version) VALUES (@TenantId, @Id, 100.0, 1)",
                            new { TenantId = t, Id = id });
                    }
                }
            }

            string sql = OptimisticUpdateBuilder.BuildVersionedUpdate(
                tableName: "tenant_orders",
                setClauses: "amount = @Amount",
                tenantColumn: "tenant_id",
                tenantParam: "TenantId");

            Task[] updates = tenants.SelectMany(t => localIds.Select(id => Task.Run(async () =>
            {
                await using var conn = new SqliteConnection(connStr);
                await conn.OpenAsync();
                await conn.ExecuteAsync("PRAGMA busy_timeout = 5000;");

                string compositeKey = CreateCompositeTenantKey(t, id);
                var order = new TenantOrder { TenantId = t, Id = id, Amount = 250m, Version = 1 };
                CasResult<TenantOrder> cas = await controller.ExecuteCasAsync(
                    order,
                    ExpectedVersion.Specific(1),
                    compositeKey,
                    static (o, _) => ValueTask.FromResult(o));

                cas.IsSuccess.Should().BeTrue();

                ConcurrencyConflict? conflict = await conn.ExecuteOptimisticAsync(
                    sql,
                    new { TenantId = t, Id = id, Amount = 250.0, ExpectedVersion = 1L },
                    ExpectedVersion.Specific(1),
                    compositeKey,
                    nameof(TenantOrder));

                conflict.Should().BeNull();
            }))).ToArray();

            await Task.WhenAll(updates);

            // Cross-tenant hostile write attempt: tenant-01 trying to update tenant-02's row at version 2 when only tenant-99 filter is passed
            await using var attackConn = new SqliteConnection(connStr);
            await attackConn.OpenAsync();
            ConcurrencyConflict? crossTenantConflict = await attackConn.ExecuteOptimisticAsync(
                sql,
                new { TenantId = "tenant-attacker", Id = "ORDER-0001", Amount = 999999.0, ExpectedVersion = 2L },
                ExpectedVersion.Specific(2),
                CreateCompositeTenantKey("tenant-attacker", "ORDER-0001"),
                nameof(TenantOrder));

            crossTenantConflict.Should().NotBeNull();
            crossTenantConflict!.ActualVersion.Should().BeNull();

            int untouchedValidRows = await attackConn.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM tenant_orders WHERE amount = 250.0 AND version = 2");
            untouchedValidRows.Should().Be(20);
        }
        finally
        {
            if (File.Exists(dbPath))
            {
                try { File.Delete(dbPath); } catch { /* best-effort temp cleanup */ }
            }
        }
    }

    [Fact]
    public async Task E2eD_FullRestWebPipeline_KestrelMinimalApi_Mediator_Result_HostileETagsAndAotProblemDetails()
    {
        var sharedOrder = new OrderMutableState { Id = "42", Total = 100.00m, Version = 1 };
        var putEnteredGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var putReleaseGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.Services.ConfigureHttpJsonOptions(opts =>
        {
            opts.SerializerOptions.TypeInfoResolverChain.Insert(0, E2eWebJsonContext.Default);
            opts.SerializerOptions.TypeInfoResolverChain.Insert(1, ConcurrencyProblemDetailsJsonContext.Default);
        });
        builder.Services.AddEricksonLopezConcurrency();
        builder.Services.AddConcurrencyAspNetCore();
        builder.Services.AddConcurrencyMediatorBehavior<UpdateOrderCommand, Result<OrderDto>>();

        await using WebApplication app = builder.Build();
        app.Urls.Add("http://127.0.0.1:0");
        app.UseConcurrencyConflictHandling();

        app.MapGet("/orders/{id}", (string id, HttpContext ctx) =>
        {
            ctx.Response.SetConcurrencyETag(new ConcurrencyVersion(sharedOrder.Version));
            return Results.Ok(new OrderDto(id, sharedOrder.Total, sharedOrder.Version));
        });

        app.MapPut("/orders/{id}", async (
            string id,
            UpdateOrderPayload payload,
            HttpContext ctx,
            IConcurrencyController controller,
            IPipelineBehavior<UpdateOrderCommand, Result<OrderDto>> behavior,
            CancellationToken ct) =>
        {
            if (!ctx.Request.Headers.ContainsKey(HeaderNames.IfMatch) &&
                !ctx.Request.Headers.ContainsKey(HeaderNames.IfNoneMatch))
            {
                return Results.StatusCode(StatusCodes.Status428PreconditionRequired);
            }

            ExpectedVersion? expected = ctx.Request.GetExpectedConcurrencyVersion();
            if (expected is null)
            {
                return Results.BadRequest();
            }

            var cmd = new UpdateOrderCommand(id, payload.NewTotal, expected.Value);
            var next = new UpdateOrderNext(cmd, controller, sharedOrder, putEnteredGate, putReleaseGate);
            Result<OrderDto> result = await behavior.Handle(cmd, next, ct);

            ctx.Response.SetConcurrencyETag(new ConcurrencyVersion(result.Value.Version));
            return Results.Ok(result.Value);
        });

        await app.StartAsync();
        try
        {
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };

            // 1. GET /orders/42 emits ETag
            HttpResponseMessage getResp = await client.GetAsync("/orders/42");
            getResp.StatusCode.Should().Be(HttpStatusCode.OK);
            getResp.Headers.ETag.Should().NotBeNull();
            getResp.Headers.ETag!.Tag.Should().Be("\"1\"");

            // 2. Hostile headers: missing If-Match -> 428; malformed W/", "abc", "-5" -> 400 (NEVER HTTP 500!)
            using (var missingReq = new HttpRequestMessage(HttpMethod.Put, "/orders/42")
            {
                Content = JsonContent.Create(new UpdateOrderPayload(150m), E2eWebJsonContext.Default.UpdateOrderPayload)
            })
            {
                HttpResponseMessage missingResp = await client.SendAsync(missingReq);
                ((int)missingResp.StatusCode).Should().Be(StatusCodes.Status428PreconditionRequired);
            }

            foreach (string hostileIfMatch in new[] { "W/\"", "\"abc\"", "\"-5\"", "\"" })
            {
                using var hostileReq = new HttpRequestMessage(HttpMethod.Put, "/orders/42")
                {
                    Content = JsonContent.Create(new UpdateOrderPayload(150m), E2eWebJsonContext.Default.UpdateOrderPayload)
                };
                hostileReq.Headers.TryAddWithoutValidation(HeaderNames.IfMatch, hostileIfMatch);

                HttpResponseMessage hostileResp = await client.SendAsync(hostileReq);
                ((int)hostileResp.StatusCode).Should().NotBe(StatusCodes.Status500InternalServerError);
                hostileResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            }

            // 3. Two concurrent PUT /orders/42 with If-Match: "1" -> 1 x 200 OK (ETag "2") and 1 x 409 Conflict (application/problem+json)
            HttpRequestMessage BuildPut(decimal total, string ifMatch)
            {
                var req = new HttpRequestMessage(HttpMethod.Put, "/orders/42")
                {
                    Content = JsonContent.Create(new UpdateOrderPayload(total), E2eWebJsonContext.Default.UpdateOrderPayload)
                };
                req.Headers.TryAddWithoutValidation(HeaderNames.IfMatch, ifMatch);
                return req;
            }

            using HttpRequestMessage put1 = BuildPut(200m, "\"1\"");
            using HttpRequestMessage put2 = BuildPut(300m, "\"1\"");

            Task<HttpResponseMessage> putTask1 = client.SendAsync(put1);
            await putEnteredGate.Task;

            Task<HttpResponseMessage> putTask2 = client.SendAsync(put2);
            putReleaseGate.TrySetResult();

            HttpResponseMessage[] putResponses = await Task.WhenAll(putTask1, putTask2);
            HttpResponseMessage winner = putResponses.Single(r => r.StatusCode == HttpStatusCode.OK);
            HttpResponseMessage loser = putResponses.Single(r => r.StatusCode == HttpStatusCode.Conflict);

            winner.Headers.ETag!.Tag.Should().Be("\"2\"");
            loser.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");

            string problemBody = await loser.Content.ReadAsStringAsync();
            ConcurrencyProblemDetails? problem = JsonSerializer.Deserialize(
                problemBody,
                ConcurrencyProblemDetailsJsonContext.Default.ConcurrencyProblemDetails);

            problem.Should().NotBeNull();
            problem!.Status.Should().Be(409);
            problem.EntityId.Should().Be("42");
            problem.ConflictType.Should().Be(nameof(ConcurrencyConflictType.VersionMismatch));
            problemBody.Should().NotContain("UPDATE ");

            // 4. Wildcard If-Match: * succeeds unconditionally against version 2 -> version 3
            using HttpRequestMessage wildcardPut = BuildPut(450m, "*");
            HttpResponseMessage wildcardResp = await client.SendAsync(wildcardPut);
            wildcardResp.StatusCode.Should().Be(HttpStatusCode.OK);
            wildcardResp.Headers.ETag!.Tag.Should().Be("\"3\"");
        }
        finally
        {
            await app.StopAsync();
        }
    }

    [Fact]
    public async Task E2eE_HighCardinality50kKeyBurst_64HotRacers_ConcurrentAbruptDisposeAsync_ZeroCorruption()
    {
        var controller = new ConcurrencyController(new ConcurrencyOptions
        {
            MaxPooledLocks = 4096
        });

        var unexpectedExceptions = new ConcurrentBag<Exception>();
        string[] hotKeys = ["hot-0", "hot-1", "hot-2", "hot-3"];

        // 1. Pre-burst 50,000 distinct keys to verify bounded pool under high cardinality
        await Parallel.ForEachAsync(
            Enumerable.Range(0, 50_000),
            new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount },
            async (idx, ct) =>
            {
                var entity = new LedgerAccount { Id = $"ephemeral-{idx}", Balance = 1m, Version = 1 };
                CasResult<LedgerAccount> res = await controller.ExecuteCasAsync(
                    entity,
                    ExpectedVersion.Specific(1),
                    entity.Id,
                    static (e, _) => ValueTask.FromResult(e),
                    ct);
                res.IsSuccess.Should().BeTrue();
            });

        // 2. Launch 64 hot racers across 4 hot keys + abrupt concurrent DisposeAsync() / Dispose() calls mid-flight
        var hotEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task[] hotWorkers = Enumerable.Range(0, 64).Select(i => Task.Run(async () =>
        {
            string key = hotKeys[i % hotKeys.Length];
            var entity = new LedgerAccount { Id = key, Balance = 10m, Version = 1 };
            try
            {
                await controller.ExecuteCasAsync(
                    entity,
                    ExpectedVersion.Any,
                    key,
                    async (e, ct) =>
                    {
                        hotEntered.TrySetResult();
                        await Task.Delay(15, ct);
                        e.Balance += 1m;
                        return e;
                    });
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException)
            {
                // Valid cooperative abort outcomes during concurrent DisposeAsync
            }
            catch (Exception ex)
            {
                unexpectedExceptions.Add(ex);
            }
        })).ToArray();

        await hotEntered.Task;

        Task[] disposeCallers =
        [
            controller.DisposeAsync().AsTask(),
            controller.DisposeAsync().AsTask(),
            Task.Run(controller.Dispose),
            Task.Run(controller.Dispose)
        ];

        await Task.WhenAll(hotWorkers.Concat(disposeCallers)).WaitAsync(TimeSpan.FromSeconds(10));

        unexpectedExceptions.Should().BeEmpty();

        // 3. Post-dispose calls must deterministically throw ObjectDisposedException
        var probe = new LedgerAccount { Id = "post-dispose", Version = 1 };
        Action verifyVerAct = () => controller.VerifyVersion(probe, ExpectedVersion.Specific(1), "post-dispose");
        verifyVerAct.Should().Throw<ObjectDisposedException>();

        var docProbe = new TokenAwareDocument { Id = "post-dispose", ConcurrencyToken = ConcurrencyToken.From("v1") };
        Action verifyTokAct = () => controller.VerifyToken(docProbe, ConcurrencyToken.From("v1"), "post-dispose");
        verifyTokAct.Should().Throw<ObjectDisposedException>();

        Func<Task> casAct = async () => await controller.ExecuteCasAsync(
            probe,
            ExpectedVersion.Specific(1),
            "post-dispose",
            static (e, _) => ValueTask.FromResult(e));
        await casAct.Should().ThrowAsync<ObjectDisposedException>();
    }

    [Fact]
    public async Task E2eF_NativeDatabaseTokensLifecycle_SymmetryAndFullRoundtrip()
    {
        var services = new ServiceCollection();
        services.AddEricksonLopezConcurrency();
        services.AddEricksonLopezConcurrencyDapper();
        using ServiceProvider sp = services.BuildServiceProvider();
        var controller = sp.GetRequiredService<IConcurrencyController>();

        // 1. Same-type reflexive and symmetric IConcurrencyToken equality across all 4 token structs
        var xminA = new XminConcurrencyToken(424242u);
        var xminB = XminConcurrencyToken.Parse("424242");
        var xminC = new XminConcurrencyToken(999999u);

        xminA.Equals((IConcurrencyToken)xminB).Should().Be(xminB.Equals((IConcurrencyToken)xminA)).And.BeTrue();
        xminA.Equals((IConcurrencyToken)xminC).Should().Be(xminC.Equals((IConcurrencyToken)xminA)).And.BeFalse();

        var rvA = new SqlServerRowVersionToken([0, 0, 0, 0, 0, 0, 0x04, 0xD2]);
        var rvB = SqlServerRowVersionToken.Parse("0x00000000000004D2");
        var rvC = new SqlServerRowVersionToken([0, 0, 0, 0, 0, 0, 0x04, 0xD3]);

        rvA.Equals((IConcurrencyToken)rvB).Should().Be(rvB.Equals((IConcurrencyToken)rvA)).And.BeTrue();
        rvA.Equals((IConcurrencyToken)rvC).Should().Be(rvC.Equals((IConcurrencyToken)rvA)).And.BeFalse();

        var scnA = new OracleRowScnToken(88776655L);
        var scnB = OracleRowScnToken.Parse("88776655");
        var scnC = new OracleRowScnToken(88776656L);

        scnA.Equals((IConcurrencyToken)scnB).Should().Be(scnB.Equals((IConcurrencyToken)scnA)).And.BeTrue();
        scnA.Equals((IConcurrencyToken)scnC).Should().Be(scnC.Equals((IConcurrencyToken)scnA)).And.BeFalse();

        var opaqueA = ConcurrencyToken.From(Guid.Parse("11111111-2222-3333-4444-555555555555").ToString("N"));
        var opaqueB = ConcurrencyToken.From("11111111222233334444555555555555");

        opaqueA.Equals((IConcurrencyToken)opaqueB).Should().Be(opaqueB.Equals((IConcurrencyToken)opaqueA)).And.BeTrue();

        // 2. Full HTTP ETag -> If-Match -> Dapper SQL WHERE -> Hydrated Token roundtrip
        var httpCtx = new DefaultHttpContext();
        httpCtx.Response.SetConcurrencyETag(opaqueA, isWeak: false);
        string emittedETag = httpCtx.Response.Headers.ETag.ToString();
        emittedETag.Should().Be($"\"{opaqueA.Value}\"");

        httpCtx.Request.Headers.IfMatch = emittedETag;
        ConcurrencyToken? parsedHttpToken = httpCtx.Request.GetExpectedConcurrencyToken();
        parsedHttpToken.Should().NotBeNull();

        var doc = new TokenAwareDocument { Id = "DOC-1", ConcurrencyToken = opaqueA };
        controller.VerifyToken(doc, parsedHttpToken!.Value, doc.Id).Should().BeNull();

        await using var conn = new SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();
        await conn.ExecuteAsync("""
            CREATE TABLE token_docs (
                id TEXT PRIMARY KEY,
                xmin_val INTEGER NOT NULL,
                row_ver BLOB NOT NULL,
                scn_val INTEGER NOT NULL,
                etag_val TEXT NOT NULL
            );
            """);

        await conn.ExecuteAsync(
            "INSERT INTO token_docs VALUES (@Id, @Xmin, @RowVer, @Scn, @ETag)",
            new
            {
                Id = "DOC-1",
                Xmin = xminA.Xmin,
                RowVer = rvA.ToByteArray(),
                Scn = scnA.RowScn,
                ETag = parsedHttpToken.Value.Value
            });

        var nextRv = new SqlServerRowVersionToken([0, 0, 0, 0, 0, 0, 0x04, 0xD3]);
        ConcurrencyConflict? tokenUpdateConflict = await conn.ExecuteOptimisticTokenAsync(
            """
            UPDATE token_docs
            SET xmin_val = @NextXmin, row_ver = @NextRowVer, scn_val = @NextScn, etag_val = @NextETag
            WHERE id = @Id AND xmin_val = @ExpectedXmin AND row_ver = @ExpectedRowVer AND scn_val = @ExpectedScn AND etag_val = @ExpectedETag
            """,
            new
            {
                Id = "DOC-1",
                NextXmin = 424243u,
                NextRowVer = nextRv.ToByteArray(),
                NextScn = 88776656L,
                NextETag = "22222222222222222222222222222222",
                ExpectedXmin = xminA.Xmin,
                ExpectedRowVer = rvA.ToByteArray(),
                ExpectedScn = scnA.RowScn,
                ExpectedETag = parsedHttpToken.Value.Value
            },
            parsedHttpToken.Value,
            "DOC-1",
            nameof(TokenAwareDocument));

        tokenUpdateConflict.Should().BeNull();

        // Stale token replay must detect TokenMismatch
        ConcurrencyConflict? staleReplay = await conn.ExecuteOptimisticTokenAsync(
            "UPDATE token_docs SET etag_val = 'stale' WHERE id = @Id AND xmin_val = @ExpectedXmin",
            new { Id = "DOC-1", ExpectedXmin = xminA.Xmin },
            xminA,
            "DOC-1",
            nameof(TokenAwareDocument));

        staleReplay.Should().NotBeNull();
        staleReplay!.ConflictType.Should().Be(ConcurrencyConflictType.TokenMismatch);

        // Hydrate updated tokens back from SQLite
        (long rawXmin, byte[] rawRv, long rawScn, string rawETag) = await conn.QuerySingleAsync<(long, byte[], long, string)>(
            "SELECT xmin_val, row_ver, scn_val, etag_val FROM token_docs WHERE id = 'DOC-1'");

        var hydratedXmin = new XminConcurrencyToken(RowVersionTypeHandler.ParseUInt32(rawXmin));
        var hydratedRv = new SqlServerRowVersionToken(rawRv);
        var hydratedScn = new OracleRowScnToken(rawScn);
        ConcurrencyToken hydratedETag = ConcurrencyToken.From(rawETag);

        hydratedXmin.Xmin.Should().Be(424243u);
        hydratedRv.Should().Be(nextRv);
        hydratedScn.RowScn.Should().Be(88776656L);
        hydratedETag.Value.Should().Be("22222222222222222222222222222222");
    }

    [Fact]
    public async Task PropertyBasedStateMachine_Seed20261213_MutualExclusionRefCountAndMonotonicityInvariants()
    {
        using var controller = new ConcurrencyController(new ConcurrencyOptions
        {
            DefaultMaxAcquisitionTimeout = TimeSpan.FromSeconds(5),
            DefaultMaxExecutionTimeout = TimeSpan.FromSeconds(5)
        });

        const int keyCount = 16;
        const int opCount = 600;
        var accounts = Enumerable.Range(0, keyCount)
            .Select(i => new LedgerAccount { Id = $"sm-key-{i}", Balance = 0m, Version = 1 })
            .ToArray();
        var activeInKey = new int[keyCount];
        int overlapViolations = 0;

        var rng = new Random(20261213);
        (int KeyIdx, int OpKind)[] schedule = Enumerable.Range(0, opCount)
            .Select(_ => (rng.Next(keyCount), rng.Next(10)))
            .ToArray();

        await Parallel.ForEachAsync(
            schedule,
            new ParallelOptions { MaxDegreeOfParallelism = 32 },
            async (item, ct) =>
            {
                int k = item.KeyIdx;
                LedgerAccount acc = accounts[k];

                if (item.OpKind == 0)
                {
                    ConcurrencyConflict? unused = controller.VerifyVersion(acc, ExpectedVersion.Any, acc.Id);
                    GC.KeepAlive(unused);
                    return;
                }

                if (item.OpKind == 1)
                {
                    using var cts = new CancellationTokenSource();
                    cts.Cancel();
                    try
                    {
                        await controller.ExecuteCasAsync(
                            acc,
                            ExpectedVersion.Any,
                            acc.Id,
                            static (a, _) => ValueTask.FromResult(a),
                            cts.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        // Expected cancellation path
                    }

                    return;
                }

                CasResult<LedgerAccount> res = await controller.ExecuteCasAsync(
                    acc,
                    ExpectedVersion.Any,
                    acc.Id,
                    async (a, _) =>
                    {
                        if (Interlocked.Increment(ref activeInKey[k]) != 1)
                        {
                            Interlocked.Increment(ref overlapViolations);
                        }

                        await Task.Yield();
                        a.Balance += 1m;

                        Interlocked.Decrement(ref activeInKey[k]);
                        return a;
                    },
                    ct);

                res.IsSuccess.Should().BeTrue();
            });

        overlapViolations.Should().Be(0);
        GetActiveLockCount(controller).Should().Be(0);
        for (int k = 0; k < keyCount; k++)
        {
            GetLockRefCount(controller, accounts[k].Id).Should().BeNull();
            accounts[k].Version.Should().Be(1 + (long)accounts[k].Balance);
        }
    }

    [System.Text.Json.Serialization.JsonSerializable(typeof(OrderDto))]
    [System.Text.Json.Serialization.JsonSerializable(typeof(UpdateOrderPayload))]
    private sealed partial class E2eWebJsonContext : System.Text.Json.Serialization.JsonSerializerContext;
}
