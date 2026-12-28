// Copyright © Erickson Lopez. MIT License.
using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.AspNetCore.DependencyInjection;
using EricksonLopez.Concurrency.AspNetCore.Extensions;
using EricksonLopez.Concurrency.AspNetCore.Middleware;
using EricksonLopez.Concurrency.AspNetCore.Models;
using EricksonLopez.Concurrency.Controllers;
using EricksonLopez.Concurrency.DependencyInjection;
using EricksonLopez.Concurrency.Diagnostics;
using EricksonLopez.Concurrency.MariaDb;
using EricksonLopez.Concurrency.Mediator;
using EricksonLopez.Concurrency.Mediator.DependencyInjection;
using EricksonLopez.Concurrency.MySql;
using EricksonLopez.Concurrency.NativeAotTests;
using EricksonLopez.Concurrency.Oracle;
using EricksonLopez.Concurrency.PostgreSql;
using EricksonLopez.Concurrency.Resolvers;
using EricksonLopez.Concurrency.Result;
using EricksonLopez.Concurrency.Sqlite;
using EricksonLopez.Concurrency.SqlServer;
using EricksonLopez.Concurrency.Testing;
using EricksonLopez.Mediator;
using EricksonLopez.Result;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

Console.WriteLine("=================================================");
Console.WriteLine(" EricksonLopez.Concurrency NativeAOT Test Suite  ");
Console.WriteLine("=================================================");

int passedTests = 0;

void Assert([DoesNotReturnIf(false)] bool condition, string testName)
{
    if (!condition)
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"[FAIL] {testName}");
        Console.ResetColor();
        throw new InvalidOperationException($"Assertion failed for: {testName}");
    }

    passedTests++;
    Console.WriteLine($"[PASS] {testName}");
}

// 1. Value Types & Tokens
Console.WriteLine("\n--- 1. Value Types & Tokens ---");

var v1 = new ConcurrencyVersion(10);
var v2 = new ConcurrencyVersion(10);
var v3 = new ConcurrencyVersion(20);

Assert(v1 == v2, "ConcurrencyVersion equality works");
Assert(v1 < v3, "ConcurrencyVersion comparison works");
Assert(v1.Next().Value == 11, "ConcurrencyVersion.Next increments value");

var exp1 = ExpectedVersion.Specific(5);
var expAny = ExpectedVersion.Any;
var expNew = ExpectedVersion.New;

Assert(exp1.Version.Value == 5, "ExpectedVersion.Specific sets number");
Assert(expAny.Kind == ExpectedVersionKind.Any, "ExpectedVersion.Any kind");
Assert(expNew.Kind == ExpectedVersionKind.New, "ExpectedVersion.New kind");

// Dialect Tokens
var xmin = new XminConcurrencyToken(12345);
Assert(xmin.TokenKind == "PostgreSql.xmin", "XminConcurrencyToken kind is PostgreSql.xmin");
Assert(xmin.Value == "12345", "XminConcurrencyToken value format is correct");

byte[] rowVerBytes = [0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x01];
var sqlServerToken = new SqlServerRowVersionToken(rowVerBytes);
Assert(sqlServerToken.TokenKind == "SqlServer.RowVersion", "SqlServerRowVersionToken kind is SqlServer.RowVersion");
Assert(sqlServerToken.Value == "0000000000000001", "SqlServerRowVersionToken value is hex-encoded");

var oracleToken = new OracleRowScnToken(998877);
Assert(oracleToken.TokenKind == "Oracle.ORA_ROWSCN", "OracleRowScnToken kind is Oracle.ORA_ROWSCN");
Assert(oracleToken.RowScn == 998877, "OracleRowScnToken SCN value is preserved");

// 2. Optimistic Concurrency Controller & CAS
Console.WriteLine("\n--- 2. Optimistic Concurrency Controller ---");

using var controller = new ConcurrencyController();

var state = new SampleEntity { Id = "ACC-100", Balance = 1000m, Version = 1 };

var casResult = await controller.ExecuteCasAsync(
    entity: state,
    expected: ExpectedVersion.Specific(1),
    entityId: state.Id,
    mutate: (acc, ct) => ValueTask.FromResult(acc with { Balance = 1200m }));

Assert(casResult.IsSuccess, "CAS with matching expected version succeeds");
Assert(casResult.Entity?.Balance == 1200m, "Mutated balance is 1200");
Assert(casResult.NewVersion.HasValue && casResult.NewVersion.Value.Value == 2, "Mutated version auto-incremented to 2");

var updatedState = casResult.Entity! with { Version = casResult.NewVersion!.Value.Value };

var failedCas = await controller.ExecuteCasAsync(
    entity: updatedState,
    expected: ExpectedVersion.Specific(1),
    entityId: state.Id,
    mutate: (acc, ct) => ValueTask.FromResult(acc with { Balance = 1500m }));

Assert(!failedCas.IsSuccess, "CAS with outdated expected version fails");
Assert(failedCas.Conflict is not null, "Conflict details are populated on failed CAS");
Assert(failedCas.Conflict!.ConflictType == ConcurrencyConflictType.VersionMismatch, "Conflict type is VersionMismatch");

// 3. Conflict Resolvers
Console.WriteLine("\n--- 3. Conflict Resolution Arbitration ---");

var lwwResolver = LastWriteWinsConflictResolver<SampleEntity>.Instance;
var resolution = await lwwResolver.ResolveAsync(
    proposedEntity: new SampleEntity { Id = "ACC-100", Balance = 1500m, Version = 1 },
    currentDatabaseEntity: new SampleEntity { Id = "ACC-100", Balance = 1200m, Version = 2 },
    conflict: failedCas.Conflict!);

Assert(resolution.IsResolved, "LastWriteWins resolves successfully");
Assert(resolution.ResolvedEntity?.Balance == 1500m, "Resolved state has proposed balance");

// 4. Result Pattern Integration
Console.WriteLine("\n--- 4. Result Pattern Integration ---");

Error error = ConcurrencyErrors.FromConflict(failedCas.Conflict!);
Assert(error.Code == ConcurrencyErrors.VersionMismatchCode, "Error code is VersionMismatchCode");
Assert(error.Type == ErrorType.Conflict, "Error type is Conflict");
Assert(error.Retryability == ErrorRetryability.Transient, "StaleState maps to Transient retryability");

// 5. OpenTelemetry Diagnostics
Console.WriteLine("\n--- 5. Diagnostics Verification ---");
ConcurrencyDiagnostics.RecordConflict(null, nameof(ConcurrencyConflictType.VersionMismatch), "Account");
ConcurrencyDiagnostics.RecordSuccess(null, "Account");
Assert(ConcurrencyDiagnostics.Meter.Name == "EricksonLopez.Concurrency", "Meter name is EricksonLopez.Concurrency");
Assert(ConcurrencyDiagnostics.ActivitySource.Name == "EricksonLopez.Concurrency", "ActivitySource name is EricksonLopez.Concurrency");

// 6. AspNetCore RFC 9110 & RFC 7807 Native AOT Serialization
Console.WriteLine("\n--- 6. AspNetCore Native AOT Serialization & Middleware ---");
var httpCtx = new DefaultHttpContext();
httpCtx.Response.Body = new MemoryStream();
httpCtx.Request.Headers.IfMatch = "W/\"";
Assert(httpCtx.Request.GetExpectedConcurrencyToken() is null, "Malformed W/\" If-Match safely returns null");
httpCtx.Request.Headers.IfMatch = "\"42\"";
Assert(httpCtx.Request.GetExpectedConcurrencyVersion()?.Version.Value == 42, "Strong If-Match \"42\" parses version 42");
httpCtx.Response.SetConcurrencyETag(new ConcurrencyVersion(42));
Assert(httpCtx.Response.Headers.ETag == "W/\"42\"", "SetConcurrencyETag formats ETag header");

var middleware = new ConcurrencyConflictMiddleware(_ => throw new ConcurrencyException(failedCas.Conflict!));
await middleware.InvokeAsync(httpCtx);
Assert(httpCtx.Response.StatusCode == 409, "ConcurrencyConflictMiddleware emits HTTP 409 under Native AOT");
string problemJson = Encoding.UTF8.GetString(((MemoryStream)httpCtx.Response.Body).ToArray());
var deserializedProblem = JsonSerializer.Deserialize(problemJson, ConcurrencyProblemDetailsJsonContext.Default.ConcurrencyProblemDetails);
Assert(deserializedProblem?.EntityId == "ACC-100", "ConcurrencyProblemDetails roundtrips via source-generated JsonSerializerContext");

// 7. Mediator Closed-Generic Value-Type Result<T> Behavior under AOT
Console.WriteLine("\n--- 7. Mediator Closed-Generic AOT Pipeline Behavior ---");
var services = new ServiceCollection();
services.AddEricksonLopezConcurrency();
services.AddConcurrencyAspNetCore();
services.AddConcurrencyMediatorBehavior<AotSampleCommand, Result<SampleEntity>>();
using ServiceProvider sp = services.BuildServiceProvider();
var behavior = sp.GetRequiredService<IPipelineBehavior<AotSampleCommand, Result<SampleEntity>>>();
Result<SampleEntity> medOutcome = await behavior.Handle(
    new AotSampleCommand(ExpectedVersion.Specific(1)),
    new AotSampleNext(state),
    CancellationToken.None);
Assert(medOutcome.IsSuccess && medOutcome.Value.Id == "ACC-100", "Closed-generic ConcurrencyBehavior<TCmd, Result<T>> resolves and executes under Native AOT");

// 8. Testing Package & All 6 SQL Dialect Lock Clauses & Classifiers
Console.WriteLine("\n--- 8. Testing Package & 6 SQL Dialect Lock/Classifier Surface ---");
var fake = new FakeConcurrencyController();
Assert(fake.VerifyVersion(state, ExpectedVersion.Specific(1), "ACC-100") is null, "FakeConcurrencyController works under AOT");
Assert("SELECT 1 -- comment".WithLock(PostgreSqlLockMode.ForUpdateNoWait).Contains("\nFOR UPDATE NOWAIT;", StringComparison.Ordinal), "PostgreSql lock comment-safe under AOT");
Assert("dbo.Accounts".WithSqlServerTableHint(SqlServerLockMode.UpdLockRowLock) == "dbo.Accounts WITH (UPDLOCK, ROWLOCK)", "SqlServer table hint works under AOT");
Assert("SELECT 1;\r\n".WithMySqlLock(MySqlLockMode.ForUpdateNowait) == "SELECT 1 FOR UPDATE NOWAIT;", "MySql lock works under AOT");
Assert("SELECT 1".WithMariaDbLockWait(3) == "SELECT 1 FOR UPDATE WAIT 3;", "MariaDb lock wait works under AOT");
Assert("SELECT 1".WithOracleLockWait(3) == "SELECT 1 FOR UPDATE WAIT 3", "Oracle lock wait works under AOT");
Assert(!SqliteConcurrencyErrorClassifier.IsTransient(new InvalidOperationException("Non-sql")), "Sqlite classifier works under AOT");

Console.WriteLine("\n=================================================");
Console.WriteLine($" ALL {passedTests} NATIVE AOT SUITE TESTS PASSED SUCCESSFULLY! ");
Console.WriteLine("=== AOT Validator: OK ===");
Console.WriteLine("=================================================");

internal sealed record AotSampleCommand(ExpectedVersion? ExpectedVersion)
    : IRequest<Result<SampleEntity>>, IConcurrencyAwareRequest<Result<SampleEntity>>
{
    public IConcurrencyToken? ConcurrencyToken => null;
}

internal readonly struct AotSampleNext(SampleEntity entity) : INext<Result<SampleEntity>>
{
    public ValueTask<Result<SampleEntity>> InvokeAsync() =>
        ValueTask.FromResult(EricksonLopez.Result.Result.Success(entity));
}
