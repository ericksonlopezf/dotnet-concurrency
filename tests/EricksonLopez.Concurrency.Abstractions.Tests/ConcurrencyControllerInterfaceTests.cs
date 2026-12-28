// Copyright © Erickson Lopez. MIT License.
using System;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Concurrency.Abstractions;
using Xunit;

namespace EricksonLopez.Concurrency.Abstractions.Tests;

public sealed class ConcurrencyControllerInterfaceTests
{
    private sealed class TestEntity : IVersionedEntity
    {
        public long Version { get; set; } = 1;
    }

    private sealed class StubController : IConcurrencyController
    {
        public ConcurrencyConflict? VerifyVersion<TEntity>(TEntity entity, ExpectedVersion expected, string entityId) where TEntity : class, IVersionedEntity => null;
        public ConcurrencyConflict? VerifyToken<TEntity>(TEntity entity, IConcurrencyToken expected, string entityId) where TEntity : class, IConcurrencyAware => null;
        public async ValueTask<CasResult<TEntity>> ExecuteCasAsync<TEntity>(
            TEntity entity,
            ExpectedVersion expected,
            string entityId,
            Func<TEntity, CancellationToken, ValueTask<TEntity>> mutate,
            CancellationToken cancellationToken = default) where TEntity : class, IVersionedEntity
        {
            var mutated = await mutate(entity, cancellationToken);
            return CasResult.Succeeded(mutated, new ConcurrencyVersion(entity.Version + 1));
        }
    }

    [Fact]
    public async Task IConcurrencyController_SyncMutateOverload_ShouldDelegateToAsyncOverload()
    {
        IConcurrencyController controller = new StubController();
        var entity = new TestEntity { Version = 10 };

        CasResult<TestEntity> result = await controller.ExecuteCasAsync(
            entity,
            ExpectedVersion.Specific(10),
            "id-1",
            (e, ct) => { e.Version = 11; return e; });

        result.IsSuccess.Should().BeTrue();
        result.Entity.Should().NotBeNull();
        result.Entity!.Version.Should().Be(11);
        result.NewVersion.Should().Be(new ConcurrencyVersion(12));

        Func<Task> nullSyncMutate = async () => await controller.ExecuteCasAsync(
            entity,
            ExpectedVersion.Specific(11),
            "id-1",
            (Func<TestEntity, CancellationToken, TestEntity>)null!);
        await nullSyncMutate.Should().ThrowAsync<ArgumentNullException>().WithParameterName("mutate");
    }

    private sealed class StubChecker : IConcurrencyChecker
    {
        public bool CheckVersion(ExpectedVersion expected, ConcurrencyVersion actual, string entityId, string entityType, [System.Diagnostics.CodeAnalysis.NotNullWhen(false)] out ConcurrencyConflict? conflict)
        {
            if (expected.Matches(actual))
            {
                conflict = null;
                return true;
            }

            conflict = ConcurrencyConflict.VersionMismatch(entityId, entityType, expected, ActualVersion.From(actual));
            return false;
        }

        public bool CheckToken(IConcurrencyToken expected, IConcurrencyToken actual, string entityId, string entityType, [System.Diagnostics.CodeAnalysis.NotNullWhen(false)] out ConcurrencyConflict? conflict)
        {
            if (expected.Equals(actual))
            {
                conflict = null;
                return true;
            }

            conflict = ConcurrencyConflict.TokenMismatch(entityId, entityType, expected, actual);
            return false;
        }
    }

    [Fact]
    public void IConcurrencyChecker_GenericCheckTokenDefaultImplementation_ShouldDelegateToInterfaceOverload()
    {
        IConcurrencyChecker checker = new StubChecker();
        var t1 = ConcurrencyToken.From("abc");
        var t2 = ConcurrencyToken.From("xyz");

        checker.CheckToken(t1, t1, "e1", "Entity", out ConcurrencyConflict? noConflict).Should().BeTrue();
        noConflict.Should().BeNull();

        checker.CheckToken(t1, t2, "e1", "Entity", out ConcurrencyConflict? conflict).Should().BeFalse();
        conflict.Should().NotBeNull();
    }
}
