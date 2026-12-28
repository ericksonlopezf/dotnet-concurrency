// Copyright © Erickson Lopez. MIT License.
using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.Controllers;
using EricksonLopez.Concurrency.DependencyInjection;
using EricksonLopez.Concurrency.Diagnostics;
using Xunit;

namespace EricksonLopez.Concurrency.Tests;

public sealed class AdversarialConcurrencyTests
{
    private sealed class TestEntity : IMutableVersionedEntity, IConcurrencyAware
    {
        public string Id { get; init; } = string.Empty;
        public long Version { get; set; } = 1;
        public string State { get; set; } = "Initial";
        public IConcurrencyToken ConcurrencyToken =>
            new ConcurrencyToken(Version.ToString(CultureInfo.InvariantCulture), "Numeric");
    }

    private sealed class BarrierSynchronizedChecker : IConcurrencyChecker
    {
        private readonly TaskCompletionSource _enteredCheck = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _continueCheck = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task EnteredCheck => _enteredCheck.Task;

        public void ReleaseCheck() => _continueCheck.TrySetResult();

        public bool CheckVersion(
            ExpectedVersion expected,
            ConcurrencyVersion actual,
            string entityId,
            string entityType,
            [System.Diagnostics.CodeAnalysis.NotNullWhen(false)] out ConcurrencyConflict? conflict)
        {
            _enteredCheck.TrySetResult();
            _continueCheck.Task.GetAwaiter().GetResult();
            return OptimisticConcurrencyChecker.Instance.CheckVersion(expected, actual, entityId, entityType, out conflict);
        }

        public bool CheckToken(
            IConcurrencyToken expected,
            IConcurrencyToken actual,
            string entityId,
            string entityType,
            [System.Diagnostics.CodeAnalysis.NotNullWhen(false)] out ConcurrencyConflict? conflict) =>
            OptimisticConcurrencyChecker.Instance.CheckToken(expected, actual, entityId, entityType, out conflict);
    }

    [Fact]
    public async Task ConRace001_DisposeDuringCheckVersion_ShouldThrowOperationCanceledAndNotObjectDisposedFromCts()
    {
        // Deterministic interleaving reproduction for CON-RACE-001:
        // Thread A acquires entity semaphore and enters CheckVersion (line 230).
        // Thread B disposes the controller (cancelling and disposing _disposeCts).
        // Thread A proceeds to line 253 and must throw OperationCanceledException without mutating the entity,
        // NOT an unhandled ObjectDisposedException from accessing _disposeCts.Token.
        var barrierChecker = new BarrierSynchronizedChecker();
        var controller = new ConcurrencyController(barrierChecker);
        var entity = new TestEntity { Id = "race-001-entity", Version = 1 };
        bool mutateCalled = false;

        Task<CasResult<TestEntity>> casTask = Task.Run(async () =>
            await controller.ExecuteCasAsync(
                entity,
                ExpectedVersion.Specific(1),
                entity.Id,
                (e, _) =>
                {
                    mutateCalled = true;
                    e.State = "MutatedAfterDispose";
                    return ValueTask.FromResult(e);
                }));

        await barrierChecker.EnteredCheck;

        controller.Dispose();
        barrierChecker.ReleaseCheck();

        Func<Task> act = async () => await casTask;
        await act.Should().ThrowAsync<OperationCanceledException>();
        mutateCalled.Should().BeFalse("mutation delegate must not execute after controller disposal");
        controller.ActiveLockCount.Should().Be(0);
        controller.PooledLockCount.Should().Be(0);
    }

    [Fact]
    public async Task ConKeyed001_DisposeBetweenInitialGuardAndAcquireLock_ShouldThrowObjectDisposedAndNotLeakActiveLock()
    {
        // Deterministic interleaving reproduction for CON-KEYED-001:
        // Thread A passes line 202 (ObjectDisposedException.ThrowIf) and enters StartActivity (line 214).
        // Inside ActivityStarted callback, controller.Dispose() executes before AcquireLock (line 217).
        // AcquireLock must reject acquisition with ObjectDisposedException inside the stripe lock
        // rather than inserting a new RefCountedLock into a cleared dictionary of a disposed controller.
        var controller = new ConcurrencyController();
        var entity = new TestEntity { Id = "keyed-001-entity", Version = 1 };
        int activeLocksObservedDuringDispose = -1;

        int disposeTriggered = 0;

        using var listener = new ActivityListener
        {
            ShouldListenTo = s => s.Name == ConcurrencyDiagnostics.SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStarted = a =>
            {
                if (a.OperationName == "concurrency.execute_cas" &&
                    Interlocked.CompareExchange(ref disposeTriggered, 1, 0) == 0)
                {
                    controller.Dispose();
                    activeLocksObservedDuringDispose = controller.ActiveLockCount;
                }
            }
        };
        ActivitySource.AddActivityListener(listener);

        Func<Task> act = async () =>
        {
            await controller.ExecuteCasAsync(
                entity,
                ExpectedVersion.Specific(1),
                entity.Id,
                (e, _) => ValueTask.FromResult(e));
        };

        var ex = await act.Should().ThrowAsync<ObjectDisposedException>();
        ex.Which.ObjectName.Should().Contain(nameof(ConcurrencyController));
        activeLocksObservedDuringDispose.Should().Be(0);
        controller.ActiveLockCount.Should().Be(0);
        controller.PooledLockCount.Should().Be(0);
    }

    [Fact]
    public async Task ConAsync001_NestedCasAcrossIndependentControllersForSameEntityId_ShouldSucceedWithoutFalseReentrancy()
    {
        // Deterministic reproduction for CON-ASYNC-001:
        // Two independent ConcurrencyController instances do not share locks and cannot deadlock each other.
        // Calling controllerB.ExecuteCasAsync("shared-id") inside controllerA.ExecuteCasAsync("shared-id")
        // must succeed rather than throwing a false-positive reentrancy InvalidOperationException.
        using var controllerA = new ConcurrencyController();
        using var controllerB = new ConcurrencyController();

        var primaryEntity = new TestEntity { Id = "shared-id", Version = 1, State = "Primary" };
        var secondaryEntity = new TestEntity { Id = "shared-id", Version = 1, State = "Secondary" };

        CasResult<TestEntity> outerResult = await controllerA.ExecuteCasAsync(
            primaryEntity,
            ExpectedVersion.Specific(1),
            "shared-id",
            async (primary, ct) =>
            {
                CasResult<TestEntity> innerResult = await controllerB.ExecuteCasAsync(
                    secondaryEntity,
                    ExpectedVersion.Specific(1),
                    "shared-id",
                    (secondary, _) =>
                    {
                        secondary.State = "SecondaryUpdated";
                        return ValueTask.FromResult(secondary);
                    },
                    ct);

                innerResult.IsSuccess.Should().BeTrue();
                primary.State = "PrimaryUpdated";
                return primary;
            });

        outerResult.IsSuccess.Should().BeTrue();
        primaryEntity.Version.Should().Be(2);
        secondaryEntity.Version.Should().Be(2);
        primaryEntity.State.Should().Be("PrimaryUpdated");
        secondaryEntity.State.Should().Be("SecondaryUpdated");
    }

    [Fact]
    public async Task ConAsync002_CallerCancellationWhenExecutionTimeoutAlsoExpires_ShouldThrowOperationCanceledNotTimeout()
    {
        // Deterministic reproduction for CON-ASYNC-002:
        // When caller's CancellationToken is canceled and executionTimeoutCts also expires before unwinding completes,
        // ExecuteCasAsync must propagate OperationCanceledException rather than masking it as TimeoutException.
        var options = new ConcurrencyOptions
        {
            DefaultMaxExecutionTimeout = TimeSpan.FromMilliseconds(15)
        };
        using var controller = new ConcurrencyController(options: options);
        using var callerCts = new CancellationTokenSource();
        var entity = new TestEntity { Id = "cancel-vs-timeout", Version = 1 };

        Func<Task> act = async () =>
        {
            await controller.ExecuteCasAsync(
                entity,
                ExpectedVersion.Specific(1),
                entity.Id,
                async (_, _) =>
                {
                    await callerCts.CancelAsync();
                    await Task.Delay(35, CancellationToken.None);
                    callerCts.Token.ThrowIfCancellationRequested();
                    return entity;
                },
                callerCts.Token);
        };

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task ConAsync003_ControllerDisposalWhenExecutionTimeoutAlsoExpires_ShouldThrowOperationCanceledNotTimeout()
    {
        // Deterministic reproduction for CON-ASYNC-002 (_disposeToken branch):
        // When controller.Dispose() is called while mutate is executing and executionTimeoutCts also expires,
        // ExecuteCasAsync must propagate OperationCanceledException rather than masking disposal as TimeoutException.
        var options = new ConcurrencyOptions
        {
            DefaultMaxExecutionTimeout = TimeSpan.FromMilliseconds(15)
        };
        var controller = new ConcurrencyController(options: options);
        var entity = new TestEntity { Id = "dispose-vs-timeout", Version = 1 };

        Func<Task> act = async () =>
        {
            await controller.ExecuteCasAsync(
                entity,
                ExpectedVersion.Specific(1),
                entity.Id,
                async (_, linkedCt) =>
                {
                    controller.Dispose();
                    await Task.Delay(35, CancellationToken.None);
                    linkedCt.ThrowIfCancellationRequested();
                    return entity;
                });
        };

        await act.Should().ThrowAsync<OperationCanceledException>();
        controller.ActiveLockCount.Should().Be(0);
        controller.PooledLockCount.Should().Be(0);
    }

    [Fact]
    public async Task ConMem001_ConcurrentDisposeAndDisposeAsync_ShouldBeIdempotentAndDrainPoolCleanly()
    {
        var controller = new ConcurrencyController();
        for (int i = 0; i < 16; i++)
        {
            var e = new TestEntity { Id = $"seed-{i}", Version = 1 };
            await controller.ExecuteCasAsync(e, ExpectedVersion.Specific(1), e.Id, (x, _) => ValueTask.FromResult(x));
        }

        controller.PooledLockCount.Should().BeGreaterThan(0);

        var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = new Task[16];
        for (int i = 0; i < 16; i++)
        {
            int workerIndex = i;
            tasks[i] = Task.Run(async () =>
            {
                await startGate.Task;
                if ((workerIndex & 1) == 0)
                {
                    controller.Dispose();
                }
                else
                {
                    await controller.DisposeAsync();
                }
            });
        }

        startGate.TrySetResult();
        await Task.WhenAll(tasks);
        controller.ActiveLockCount.Should().Be(0);
        controller.PooledLockCount.Should().Be(0);
    }

    [Fact]
    public void Property_ConcurrencyVersion_TotalOrderingAndIncrementAlgebra()
    {
        // Algebraic property verification across 500 generated version triples (a, b, c) + boundary values
        var rng = new Random(20261106);
        long[] pool = new long[128];
        pool[0] = 0;
        pool[1] = 1;
        pool[2] = 2;
        pool[3] = int.MaxValue;
        pool[4] = long.MaxValue - 1;
        pool[5] = long.MaxValue;
        for (int i = 6; i < pool.Length; i++)
        {
            pool[i] = rng.NextInt64(0, long.MaxValue);
        }

        for (int i = 0; i < pool.Length; i++)
        {
            var a = new ConcurrencyVersion(pool[i]);
            var aCopy = new ConcurrencyVersion(pool[i]);
            // Reflexivity
            a.CompareTo(aCopy).Should().Be(0);
            (a == aCopy).Should().BeTrue();
            (a <= aCopy).Should().BeTrue();
            (a >= aCopy).Should().BeTrue();
            a.GetHashCode().Should().Be(aCopy.GetHashCode());

            // Strict monotonicity of Next() for all values < long.MaxValue
            if (a.Value < long.MaxValue)
            {
                ConcurrencyVersion next = a.Next();
                (next > a).Should().BeTrue();
                next.Value.Should().Be(a.Value + 1);
            }
            else
            {
                Action overflow = () => _ = a.Next();
                overflow.Should().Throw<OverflowException>();
            }

            for (int j = 0; j < 16; j++)
            {
                var b = new ConcurrencyVersion(pool[(i + j) % pool.Length]);
                var c = new ConcurrencyVersion(pool[(i + j * 3) % pool.Length]);

                // Antisymmetry
                int ab = a.CompareTo(b);
                int ba = b.CompareTo(a);
                Math.Sign(ab).Should().Be(-Math.Sign(ba));

                // Totality
                (a < b || a == b || a > b).Should().BeTrue();

                // Transitivity
                if (a <= b && b <= c)
                {
                    (a <= c).Should().BeTrue();
                }
            }
        }
    }

    [Fact]
    public void Property_ExpectedVersion_MatchingAlgebra()
    {
        var checker = OptimisticConcurrencyChecker.Instance;
        long[] versions = [0L, 1L, 2L, 42L, 10_000L, long.MaxValue];

        foreach (long v in versions)
        {
            var actual = new ConcurrencyVersion(v);

            // ExpectedVersion.Any matches every valid ConcurrencyVersion
            checker.CheckVersion(ExpectedVersion.Any, actual, "id", "Entity", out var anyConflict).Should().BeTrue();
            anyConflict.Should().BeNull();

            // ExpectedVersion.New matches iff v == 0
            bool isNew = checker.CheckVersion(ExpectedVersion.New, actual, "id", "Entity", out var newConflict);
            isNew.Should().Be(v == 0);
            if (v == 0)
            {
                newConflict.Should().BeNull();
            }
            else
            {
                newConflict.Should().NotBeNull();
            }

            // ExpectedVersion.Exists matches iff v > 0
            bool exists = checker.CheckVersion(ExpectedVersion.Exists, actual, "id", "Entity", out var existsConflict);
            exists.Should().Be(v > 0);
            if (v > 0)
            {
                existsConflict.Should().BeNull();
            }
            else
            {
                existsConflict.Should().NotBeNull();
            }

            // ExpectedVersion.Specific(v) matches iff actual.Value == v
            if (v > 0)
            {
                var expectedSpecific = ExpectedVersion.Specific(v);
                checker.CheckVersion(expectedSpecific, actual, "id", "Entity", out var eqConflict).Should().BeTrue();
                eqConflict.Should().BeNull();

                if (v < long.MaxValue)
                {
                    checker.CheckVersion(expectedSpecific, actual.Next(), "id", "Entity", out var neqConflict).Should().BeFalse();
                    neqConflict.Should().NotBeNull();
                }
            }
        }
    }

    [Fact]
    public async Task ExecuteCasAsync_UnderSuppressedExecutionContextFlow_ShouldRestoreReentrancyNodeAndAllowSequentialCalls()
    {
        using var controller = new ConcurrencyController();
        var entity = new TestEntity { Id = "suppressed-flow-entity", Version = 1 };

        // Run on a dedicated thread-pool work item where ExecutionContext flow is suppressed
        await Task.Run(async () =>
        {
            AsyncFlowControl flowControl = ExecutionContext.SuppressFlow();
            try
            {
                CasResult<TestEntity> first = await controller.ExecuteCasAsync(
                    entity,
                    ExpectedVersion.Specific(1),
                    entity.Id,
                    (e, _) =>
                    {
                        e.State = "First";
                        return ValueTask.FromResult(e);
                    });
                first.IsSuccess.Should().BeTrue();
                entity.Version.Should().Be(2);

                CasResult<TestEntity> second = await controller.ExecuteCasAsync(
                    entity,
                    ExpectedVersion.Specific(2),
                    entity.Id,
                    (e, _) =>
                    {
                        e.State = "Second";
                        return ValueTask.FromResult(e);
                    });
                second.IsSuccess.Should().BeTrue();
                entity.Version.Should().Be(3);
                entity.State.Should().Be("Second");
            }
            finally
            {
                flowControl.Undo();
            }
        });
    }

    [Fact]
    public async Task ExecuteCasAsync_CallerCancellationDuringCheckVersion_ShouldThrowOperationCanceledAndNotInvokeMutate()
    {
        var barrierChecker = new BarrierSynchronizedChecker();
        using var controller = new ConcurrencyController(barrierChecker);
        using var callerCts = new CancellationTokenSource();
        var entity = new TestEntity { Id = "cancel-during-check", Version = 1 };
        bool mutateCalled = false;

        Task<CasResult<TestEntity>> casTask = Task.Run(async () =>
            await controller.ExecuteCasAsync(
                entity,
                ExpectedVersion.Specific(1),
                entity.Id,
                (e, _) =>
                {
                    mutateCalled = true;
                    e.State = "ShouldNotMutate";
                    return ValueTask.FromResult(e);
                },
                callerCts.Token));

        await barrierChecker.EnteredCheck;
        await callerCts.CancelAsync();
        barrierChecker.ReleaseCheck();

        Func<Task> act = async () => await casTask;
        await act.Should().ThrowAsync<OperationCanceledException>();
        mutateCalled.Should().BeFalse("synchronous mutate delegate must not execute when caller CancellationToken was canceled before mutate");
        entity.Version.Should().Be(1);
        entity.State.Should().Be("Initial");
        controller.ActiveLockCount.Should().Be(0);
    }

    [Fact]
    public async Task ExecuteCasAsync_ConcurrentDisposeWithThrowOnUnresolvedConflictAndDiagnostics_ShouldMaintainInvariants()
    {
        int stoppedActivities = 0;
        using var listener = new ActivityListener
        {
            ShouldListenTo = s => s.Name == ConcurrencyDiagnostics.SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = a =>
            {
                if (a.OperationName == "concurrency.execute_cas" &&
                    a.GetTagItem("concurrency.entity_id") is string id &&
                    id.StartsWith("dispose-throw-diag-", StringComparison.Ordinal))
                {
                    Interlocked.Increment(ref stoppedActivities);
                }
            }
        };
        ActivitySource.AddActivityListener(listener);

        var options = new ConcurrencyOptions
        {
            ThrowOnUnresolvedConflict = true,
            EnableDiagnostics = true,
            RecordDetailedActivityTags = true
        };
        var controller = new ConcurrencyController(options: options);
        var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        const int workers = 24;
        var tasks = new Task[workers + 1];
        for (int i = 0; i < workers; i++)
        {
            int idx = i;
            tasks[i] = Task.Run(async () =>
            {
                await startGate.Task;
                var entity = new TestEntity { Id = $"dispose-throw-diag-{idx % 4}", Version = 2 };
                try
                {
                    // Half trigger conflicts (ExpectedVersion.Specific(1) vs Version 2), half succeed (ExpectedVersion.Any)
                    ExpectedVersion expected = (idx & 1) == 0 ? ExpectedVersion.Specific(1) : ExpectedVersion.Any;
                    await controller.ExecuteCasAsync(
                        entity,
                        expected,
                        entity.Id,
                        async (e, ct) =>
                        {
                            await Task.Yield();
                            ct.ThrowIfCancellationRequested();
                            return e;
                        });
                }
                catch (Exception ex) when (ex is ConcurrencyException or ObjectDisposedException or OperationCanceledException)
                {
                    // Expected outcomes under concurrent conflict + controller disposal
                }
            });
        }

        tasks[workers] = Task.Run(async () =>
        {
            await startGate.Task;
            await Task.Yield();
            controller.Dispose();
        });

        startGate.TrySetResult();
        await Task.WhenAll(tasks);

        controller.ActiveLockCount.Should().Be(0);
        controller.PooledLockCount.Should().Be(0);
        stoppedActivities.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task RefreshAndRetryConflictResolver_WithIntMaxValueMaxRetries_ShouldNotOverflowAndShouldHonorBackoff()
    {
        int observedAttempts = 0;
        int lastDelayAttempt = 0;
        var refreshedEntity = new TestEntity { Id = "retry-max", Version = 5, State = "Refreshed" };

        var resolver = new EricksonLopez.Concurrency.Resolvers.RefreshAndRetryConflictResolver<TestEntity>(
            refreshDelegate: (_, _) =>
            {
                int current = Interlocked.Increment(ref observedAttempts);
                return ValueTask.FromResult<TestEntity?>(current >= 4 ? refreshedEntity : null);
            },
            reapplyDelegate: (proposed, latest) =>
            {
                latest.State = $"{latest.State}+{proposed.State}";
                return latest;
            },
            maxRetries: int.MaxValue,
            retryDelayProvider: attempt =>
            {
                attempt.Should().BeGreaterThan(0);
                lastDelayAttempt = attempt;
                return TimeSpan.Zero;
            });

        resolver.MaxRetries.Should().Be(int.MaxValue);

        var proposed = new TestEntity { Id = "retry-max", Version = 1, State = "LocalDelta" };
        var conflict = ConcurrencyConflict.VersionMismatch("retry-max", nameof(TestEntity), ExpectedVersion.Specific(1), ActualVersion.From(5));

        ConflictResolution<TestEntity> resolution = await resolver.ResolveAsync(proposed, null, conflict);
        resolution.IsResolved.Should().BeTrue();
        observedAttempts.Should().Be(4);
        lastDelayAttempt.Should().Be(3);
        resolution.ResolvedEntity!.State.Should().Be("Refreshed+LocalDelta");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(8)]
    [InlineData(16)]
    [InlineData(32)]
    [InlineData(64)]
    [InlineData(128)]
    [InlineData(256)]
    [InlineData(512)]
    [InlineData(1024)]
    public async Task Stress_ConcurrentCasAcrossContentionLevels_ShouldGuaranteeExactlyOneWinnerPerVersionAndZeroLeaks(int workerCount)
    {
        using var controller = new ConcurrencyController();
        var entity = new TestEntity { Id = $"stress-entity-{workerCount}", Version = 1 };
        int successCount = 0;
        int conflictCount = 0;
        int concurrentInsideMutate = 0;
        int maxObservedConcurrentMutate = 0;

        var tasks = new Task[workerCount];
        for (int i = 0; i < workerCount; i++)
        {
            tasks[i] = Task.Run(async () =>
            {
                CasResult<TestEntity> result = await controller.ExecuteCasAsync(
                    entity,
                    ExpectedVersion.Specific(1),
                    entity.Id,
                    async (e, _) =>
                    {
                        int current = Interlocked.Increment(ref concurrentInsideMutate);
                        int snapshot;
                        do
                        {
                            snapshot = Volatile.Read(ref maxObservedConcurrentMutate);
                            if (current <= snapshot)
                            {
                                break;
                            }
                        }
                        while (Interlocked.CompareExchange(ref maxObservedConcurrentMutate, current, snapshot) != snapshot);

                        await Task.Yield();
                        Interlocked.Decrement(ref concurrentInsideMutate);
                        return e;
                    });

                if (result.IsSuccess)
                {
                    Interlocked.Increment(ref successCount);
                }
                else
                {
                    Interlocked.Increment(ref conflictCount);
                }
            });
        }

        await Task.WhenAll(tasks);

        // Invariant 1: Mutual exclusion inside mutate delegate
        maxObservedConcurrentMutate.Should().Be(1);
        // Invariant 2: Linearizable CAS — exactly 1 winner for ExpectedVersion.Specific(1), N-1 losers
        successCount.Should().Be(1);
        conflictCount.Should().Be(workerCount - 1);
        entity.Version.Should().Be(2);
        // Invariant 3: Zero leaked active locks after all workers complete
        controller.ActiveLockCount.Should().Be(0);
        controller.GetLockRefCount(entity.Id).Should().BeNull();
    }

    [Fact]
    public async Task Fuzz_RandomizedConcurrencyOperationSequences_ShouldMaintainAllSafetyAndLifecycleInvariants()
    {
        // Deterministic seed fuzzing over interleaved operations:
        // (0) ExpectedVersion.Any sequential increment
        // (1) ExpectedVersion.Specific(stale) conflict
        // (2) Pre-canceled token OperationCanceledException
        // (3) Mid-mutation caller cancellation
        // (4) Delegate exception fault unwind
        const int workers = 24;
        const int opsPerWorker = 20;
        const int entityBuckets = 6;

        using var controller = new ConcurrencyController();
        var entities = new TestEntity[entityBuckets];
        for (int i = 0; i < entityBuckets; i++)
        {
            entities[i] = new TestEntity { Id = $"fuzz-entity-{i}", Version = 1 };
        }

        int totalSuccessIncrements = 0;
        var tasks = new Task[workers];

        for (int w = 0; w < workers; w++)
        {
            int workerSeed = 9001 + w * 7919;
            tasks[w] = Task.Run(async () =>
            {
                var rng = new Random(workerSeed);
                for (int step = 0; step < opsPerWorker; step++)
                {
                    int bucket = rng.Next(entityBuckets);
                    TestEntity target = entities[bucket];
                    int opKind = rng.Next(5);

                    switch (opKind)
                    {
                        case 0:
                            {
                                var res = await controller.ExecuteCasAsync(
                                    target,
                                    ExpectedVersion.Any,
                                    target.Id,
                                    async (e, _) =>
                                    {
                                        await Task.Yield();
                                        return e;
                                    });
                                res.IsSuccess.Should().BeTrue();
                                Interlocked.Increment(ref totalSuccessIncrements);
                                break;
                            }
                        case 1:
                            {
                                var res = await controller.ExecuteCasAsync(
                                    target,
                                    ExpectedVersion.New,
                                    target.Id,
                                    (e, _) => ValueTask.FromResult(e));
                                res.IsConflict.Should().BeTrue();
                                break;
                            }
                        case 2:
                            {
                                using var canceledCts = new CancellationTokenSource();
                                await canceledCts.CancelAsync();
                                Func<Task> act = async () => await controller.ExecuteCasAsync(
                                    target,
                                    ExpectedVersion.Any,
                                    target.Id,
                                    (e, _) => ValueTask.FromResult(e),
                                    canceledCts.Token);
                                await act.Should().ThrowAsync<OperationCanceledException>();
                                break;
                            }
                        case 3:
                            {
                                using var midCts = new CancellationTokenSource();
                                Func<Task> act = async () => await controller.ExecuteCasAsync(
                                    target,
                                    ExpectedVersion.Any,
                                    target.Id,
                                    async (e, ct) =>
                                    {
                                        await midCts.CancelAsync();
                                        ct.ThrowIfCancellationRequested();
                                        return e;
                                    },
                                    midCts.Token);
                                await act.Should().ThrowAsync<OperationCanceledException>();
                                break;
                            }
                        case 4:
                            {
                                Func<Task> act = async () => await controller.ExecuteCasAsync(
                                    target,
                                    ExpectedVersion.Any,
                                    target.Id,
                                    (_, _) => throw new InvalidOperationException("Simulated delegate fault"));
                                await act.Should().ThrowAsync<InvalidOperationException>();
                                break;
                            }
                    }
                }
            });
        }

        await Task.WhenAll(tasks);

        // Total version increments across all entities must equal totalSuccessIncrements
        long sumVersionDeltas = 0;
        for (int i = 0; i < entityBuckets; i++)
        {
            sumVersionDeltas += entities[i].Version - 1;
            controller.GetLockRefCount(entities[i].Id).Should().BeNull();
        }

        sumVersionDeltas.Should().Be(totalSuccessIncrements);
        controller.ActiveLockCount.Should().Be(0);
    }
}

