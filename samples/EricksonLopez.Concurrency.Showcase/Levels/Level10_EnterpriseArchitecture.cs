// Copyright © Erickson Lopez. MIT License.
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.AspNetCore.Extensions;
using EricksonLopez.Concurrency.AspNetCore.Middleware;
using EricksonLopez.Concurrency.AspNetCore.Models;
using EricksonLopez.Concurrency.Controllers;
using EricksonLopez.Concurrency.Dapper;
using EricksonLopez.Concurrency.DependencyInjection;
using EricksonLopez.Concurrency.Mediator;
using EricksonLopez.Concurrency.Showcase.Models;
using EricksonLopez.Concurrency.Testing;
using EricksonLopez.Mediator;
using EricksonLopez.Result;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace EricksonLopez.Concurrency.Showcase.Levels;

public sealed class Level10_EnterpriseArchitecture : ILevel
{
    public int LevelNumber => 10;

    public string Title => "Enterprise Architecture (CQRS, Mediator & Multi-Tenancy)";

    Task ILevel.RunAsync() => RunAsync();
    public static async Task RunAsync()
    {
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine("\n===============================================================================");
        Console.WriteLine(" LEVEL 10: ENTERPRISE ARCHITECTURE (CQRS, MEDIATOR, MULTI-TENANCY, TESTING & HTTP)");
        Console.WriteLine("===============================================================================");
        Console.ResetColor();

        // 1. Enterprise Dependency Injection Configuration
        var services = new ServiceCollection();
        services.AddEricksonLopezConcurrency();

        using ServiceProvider serviceProvider = services.BuildServiceProvider();
        var controller = serviceProvider.GetRequiredService<IConcurrencyController>();

        var behavior = new ConcurrencyBehavior<TransferFundsCommand, Result<TransferResult>>();
        Console.WriteLine("[1] Pipeline Behavior ConcurrencyBehavior<TRequest, TResponse> instantiated with ActivitySource.");

        // 2. Command Dispatch with Matching Optimistic Version (Success)
        Console.WriteLine("\n[2] Processing TransferFundsCommand via ConcurrencyBehavior with ExpectedVersion=1:");

        var successCommand = new TransferFundsCommand(
            SourceAccountId: "ACC-5001",
            TargetAccountId: "ACC-5002",
            Amount: 250.00m,
            ExpectedVersion: ExpectedVersion.Specific(1));

        var successNext = new TransferFundsNext(successCommand, controller);
        Result<TransferResult> successResult = await behavior.Handle(successCommand, successNext, CancellationToken.None);

        if (successResult.IsSuccess)
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"    -> Transfer Successful! TX: {successResult.Value.TransactionId}, Amount: {successResult.Value.Amount:C}, New Version: {successResult.Value.NewVersion}");
            Console.ResetColor();
        }

        // 3. Command Dispatch with Stale Optimistic Version (Conflict)
        Console.WriteLine("\n[3] Processing TransferFundsCommand with Stale ExpectedVersion=99 (Conflict):");

        var staleCommand = new TransferFundsCommand(
            SourceAccountId: "ACC-5001",
            TargetAccountId: "ACC-5002",
            Amount: 100.00m,
            ExpectedVersion: ExpectedVersion.Specific(99));

        var staleNext = new TransferFundsNext(staleCommand, controller);
        Result<TransferResult> staleResult = await behavior.Handle(staleCommand, staleNext, CancellationToken.None);

        if (staleResult.IsFailure)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine($"    -> Command rejected by Concurrency Pipeline Behavior!");
            Console.WriteLine($"    -> Error: [{staleResult.Error?.Code}] {staleResult.Error?.Description}");
            Console.ResetColor();
        }

        // 4. Multi-Tenancy Isolation with OptimisticUpdateBuilder
        Console.WriteLine("\n[4] Multi-Tenant Isolation via Dapper Optimistic Predicates:");

        string multiTenantSql = OptimisticUpdateBuilder.BuildVersionedUpdate(
            tableName: "tenant_accounts",
            setClauses: "balance = @Balance",
            idColumn: "id",
            versionColumn: "version",
            idParam: "Id",
            versionParam: "ExpectedVersion",
            tenantColumn: "tenant_id",
            tenantParam: "TenantId");

        Console.WriteLine($"    -> Generated SQL query:\n       {multiTenantSql}");

        // 5. Test Double Framework: FakeConcurrencyController & ConcurrencyConflictBuilder
        Console.WriteLine("\n[5] Unit Testing Harness (EricksonLopez.Concurrency.Testing):");

        var fakeController = new FakeConcurrencyController();

        // Build a simulated conflict with ConcurrencyConflictBuilder
        ConcurrencyConflict testConflict = new ConcurrencyConflictBuilder()
            .WithEntityId("ACC-TEST-99")
            .WithEntityType("BankAccount")
            .WithConflictType(ConcurrencyConflictType.VersionMismatch)
            .WithClassification(ConcurrencyConflictClassification.Transient)
            .WithVersions(ExpectedVersion.Specific(5), ActualVersion.From(6))
            .WithMetadata("testRunner", "ShowcaseUnitTester")
            .Build();

        fakeController.WithConflictOnNextWrite(testConflict);

        var testAccount = new BankAccount("ACC-TEST-99", "Test Owner", 500m, 5);
        ConcurrencyConflict? simulatedConflict = fakeController.VerifyVersion(testAccount, ExpectedVersion.Specific(5), testAccount.AccountId);

        Console.WriteLine($"    -> FakeConcurrencyController recorded invocation: Total={fakeController.TotalInvocations}");
        Console.WriteLine($"    -> VerifyVersionInvocations count: {fakeController.VerifyVersionInvocations.Count}");
        Console.WriteLine($"    -> Simulated conflict returned: Entity='{simulatedConflict?.EntityId}', Msg='{simulatedConflict?.Message}'");

        // GAP 4: WithSuccessOnNextWrite \u2014 queue-based explicit version on next CAS
        fakeController.Reset();
        fakeController.WithSuccessOnNextWrite(nextVersion: 42L);
        CasResult<BankAccount> queuedSuccessResult = await fakeController.ExecuteCasAsync(
            testAccount, ExpectedVersion.Specific(5), testAccount.AccountId,
            (a, ct) => ValueTask.FromResult(a));
        Console.WriteLine($"    -> WithSuccessOnNextWrite(42): IsSuccess={queuedSuccessResult.IsSuccess}, NewVersion={queuedSuccessResult.NewVersion}");

        // GAP 4: WithConflictOnNextWrite(type, entityId, entityType, classification) \u2014 synthesized overload
        fakeController.WithConflictOnNextWrite(
            ConcurrencyConflictType.VersionMismatch,
            entityId: "ACC-TEST-99",
            entityType: "BankAccount",
            classification: ConcurrencyConflictClassification.Transient);
        CasResult<BankAccount> queuedConflictResult = await fakeController.ExecuteCasAsync(
            testAccount, ExpectedVersion.Specific(5), testAccount.AccountId,
            (a, ct) => ValueTask.FromResult(a));
        Console.WriteLine($"    -> WithConflictOnNextWrite(type,...): IsSuccess={queuedConflictResult.IsSuccess}, Conflict={queuedConflictResult.Conflict?.ConflictType}");

        // 6. ASP.NET Core RFC 7807 ProblemDetails & HTTP Result Mapping
        Console.WriteLine("\n[6] ASP.NET Core Integration (RFC 7807 ProblemDetails & HTTP Status 409):");

        if (simulatedConflict is not null)
        {
            ConcurrencyProblemDetails problemDetails = ConcurrencyProblemDetails.From(simulatedConflict, "/api/v1/accounts/ACC-TEST-99");
            Console.WriteLine($"    -> ProblemDetails Status: {problemDetails.Status} Conflict (409)");
            Console.WriteLine($"    -> Title:                 {problemDetails.Title}");
            Console.WriteLine($"    -> Detail:                {problemDetails.Detail}");
            Console.WriteLine($"    -> ConflictType:          {problemDetails.ConflictType}");
            Console.WriteLine($"    -> Classification:        {problemDetails.Classification}");
            Console.WriteLine($"    -> Instance Path:         {problemDetails.Instance}");

            // Execute ConcurrencyConflictHttpResult & ConcurrencyConflictMiddleware against in-memory HttpContext
            var httpContext = new DefaultHttpContext();
            httpContext.Request.Path = "/api/v1/accounts/ACC-TEST-99";
            httpContext.Request.Headers.IfMatch = "*";
            ExpectedVersion? wildcardExists = httpContext.Request.GetExpectedConcurrencyVersion();
            httpContext.Request.Headers.IfMatch = string.Empty;
            httpContext.Request.Headers.IfNoneMatch = "*";
            ExpectedVersion? wildcardNew = httpContext.Request.GetExpectedConcurrencyVersion();
            httpContext.Response.Body = new MemoryStream();
            httpContext.Response.SetConcurrencyETag(new ConcurrencyVersion(6), isWeak: false);
            httpContext.Response.SetConcurrencyETag(6L, isWeak: true);
            httpContext.Response.SetConcurrencyETag(ConcurrencyToken.From("tok-http-6", "String"), isWeak: true);
            await Results.Extensions.ConcurrencyConflict(simulatedConflict, "/api/v1/accounts/ACC-TEST-99").ExecuteAsync(httpContext);
            Console.WriteLine($"    -> HttpResult Status={httpContext.Response.StatusCode}, WildcardExists={wildcardExists}, WildcardNew={wildcardNew}, BodyBytes={httpContext.Response.Body.Length}");

            var mwContext = new DefaultHttpContext();
            mwContext.Request.Path = "/api/v1/accounts/ACC-TEST-99";
            mwContext.Response.Body = new MemoryStream();
            var conflictMiddleware = new ConcurrencyConflictMiddleware(_ => throw new ConcurrencyException(simulatedConflict));
            await conflictMiddleware.InvokeAsync(mwContext);
            Console.WriteLine($"    -> Middleware caught ConcurrencyException -> Status={mwContext.Response.StatusCode}, ETag={mwContext.Response.Headers.ETag}");
        }

        // 7. Architectural Boundary Demarcation (ADR-001)
        Console.WriteLine("\n[7] Architectural Demarcation (ADR-001):");
        Console.WriteLine(@"    - Concurrency is responsible for detecting and classifying conflicts (e.g., Transient vs NonRetryable).
    - Resilience (or application orchestration policies) is responsible for managing backoff, jitter, and retries.
    - Zero circular coupling: Clean Separation of Concerns (SRP).");
    }
}
