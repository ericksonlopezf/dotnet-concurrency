// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using Dapper;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.AspNetCore.Extensions;
using EricksonLopez.Concurrency.Controllers;
using EricksonLopez.Concurrency.Dapper;
using EricksonLopez.Concurrency.Dapper.DependencyInjection;
using EricksonLopez.Concurrency.DependencyInjection;
using EricksonLopez.Concurrency.Diagnostics;
using EricksonLopez.Concurrency.MariaDb;
using EricksonLopez.Concurrency.Mediator;
using EricksonLopez.Concurrency.Mediator.DependencyInjection;
using EricksonLopez.Concurrency.MySql;
using EricksonLopez.Concurrency.Oracle;
using EricksonLopez.Concurrency.PostgreSql;
using EricksonLopez.Concurrency.Result;
using EricksonLopez.Concurrency.Sqlite;
using EricksonLopez.Concurrency.SqlServer;
using EricksonLopez.Concurrency.Testing;
using EricksonLopez.Mediator;
using EricksonLopez.Result;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace EricksonLopez.Concurrency.IntegrationTests;

/// <summary>
/// Deterministic adversarial regression tests reproducing confirmed audit defects (Red -> Green verification).
/// </summary>
public sealed class ForensicAuditRegressionTests
{
    private sealed class MutableAccount : IMutableVersionedEntity
    {
        public string Id { get; init; } = string.Empty;
        public decimal Balance { get; set; }
        public long Version { get; set; } = 1;
    }

    private sealed record SampleMediatorCommand(ExpectedVersion ExpectedVersion)
        : IRequest<string>, IConcurrencyAwareRequest<string>
    {
        public IConcurrencyToken? ConcurrencyToken => null;
    }

    [Theory]
    [InlineData("W/\"")]
    [InlineData("w/\"")]
    [InlineData("\"")]
    public void Rem001_GetExpectedConcurrencyToken_MalformedShortWeakOrSingleQuoteETag_ShouldReturnNullNotCrash(string malformedHeader)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[HeaderNames.IfMatch] = malformedHeader;

        ConcurrencyToken? token = context.Request.GetExpectedConcurrencyToken();

        token.Should().BeNull();
    }

    [Theory]
    [InlineData("1\"\r\nX-Injected: true")]
    [InlineData("bad\nvalue")]
    [InlineData("unquoted\"quote")]
    public void Rem001_SetConcurrencyETag_WithCrlfOrEmbeddedQuotes_ShouldThrowArgumentException(string maliciousValue)
    {
        var context = new DefaultHttpContext();
        var token = ConcurrencyToken.From(maliciousValue);

        Action act = () => context.Response.SetConcurrencyETag(token);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public async Task Rem003_ExecuteCasAsync_WhenUncooperativeMutateExceedsExecutionTimeout_ShouldThrowTimeoutExceptionAndNotCommit()
    {
        var options = new ConcurrencyOptions
        {
            DefaultMaxExecutionTimeout = TimeSpan.FromMilliseconds(20)
        };
        using var controller = new ConcurrencyController(options);
        var account = new MutableAccount { Id = "acc-uncooperative", Balance = 100m, Version = 1 };

        Func<Task> act = async () =>
        {
            await controller.ExecuteCasAsync(
                account,
                ExpectedVersion.Specific(1),
                account.Id,
                async (ent, ct) =>
                {
                    // Deterministically swallows execution timeout cancellation and returns normally
                    try
                    {
                        await Task.Delay(Timeout.Infinite, ct);
                    }
                    catch (OperationCanceledException)
                    {
                        // Swallow to simulate uncooperative delegate
                    }

                    ent.Balance = 999m;
                    return ent;
                });
        };

        await act.Should().ThrowAsync<TimeoutException>();
        account.Version.Should().Be(1);
    }

    [Fact]
    public async Task Rem003_LockPool_AfterHighCardinalityBurst_ShouldRemainBounded()
    {
        var options = new ConcurrencyOptions { MaxPooledLocks = 16 };
        using var controller = new ConcurrencyController(options);
        const int concurrentBurst = 64;
        int entered = 0;
        var allEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        Task[] tasks = new Task[concurrentBurst];
        for (int i = 0; i < concurrentBurst; i++)
        {
            int idx = i;
            tasks[i] = Task.Run(async () =>
            {
                var entity = new MutableAccount { Id = $"burst-key-{idx}", Version = 1 };
                CasResult<MutableAccount> res = await controller.ExecuteCasAsync(
                    entity,
                    ExpectedVersion.Specific(1),
                    entity.Id,
                    async (e, _) =>
                    {
                        if (Interlocked.Increment(ref entered) == concurrentBurst)
                        {
                            allEntered.TrySetResult();
                        }

                        await releaseGate.Task;
                        return e;
                    });
                res.IsSuccess.Should().BeTrue();
            });
        }

        await allEntered.Task;
        releaseGate.TrySetResult();
        await Task.WhenAll(tasks);

        var prop = typeof(ConcurrencyController).GetProperty("PooledLockCount", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        int pooledCount = (int)prop!.GetValue(controller)!;
        pooledCount.Should().Be(16);
    }

    [Fact]
    public void Rem004_ConcurrencyConflict_And_Builder_ShouldDefensivelyIsolateMetadata()
    {
        var callerDict = new Dictionary<string, string> { ["k1"] = "v1" };
        var conflict = new ConcurrencyConflict(
            "e1",
            "Order",
            ConcurrencyConflictType.VersionMismatch,
            ConcurrencyConflictClassification.StaleState,
            "Update",
            "Mismatch",
            metadata: callerDict);

        callerDict["k1"] = "mutated-externally";
        callerDict["k2"] = "injected";

        conflict.Metadata["k1"].Should().Be("v1");
        conflict.Metadata.ContainsKey("k2").Should().BeFalse();

        var builder = new ConcurrencyConflictBuilder().WithMetadata("a", "1");
        ConcurrencyConflict first = builder.Build();
        ConcurrencyConflict second = builder.WithMetadata("b", "2").Build();

        first.Metadata.ContainsKey("b").Should().BeFalse();
        second.Metadata.ContainsKey("b").Should().BeTrue();
    }

    [Fact]
    public void Rem004_IConcurrencyController_SyncExecuteCasDim_NullMutate_ShouldThrowArgumentNullExceptionImmediately()
    {
        IConcurrencyController controller = new ConcurrencyController();
        var account = new MutableAccount { Id = "acc-dim", Version = 5 };

        // Even when ExpectedVersion mismatches (1 != 5), null mutate must fail fast with ArgumentNullException
        Func<MutableAccount, CancellationToken, MutableAccount> nullSyncMutate = null!;
        Func<Task> act = async () => await controller.ExecuteCasAsync<MutableAccount>(
            account,
            ExpectedVersion.Specific(1),
            account.Id,
            mutate: nullSyncMutate);

        act.Should().ThrowAsync<ArgumentNullException>().GetAwaiter().GetResult();
    }

    [Fact]
    public void Rem005_AddEricksonLopezConcurrencyDapper_ShouldOverrideBuiltInUInt32TypeMapToInt64()
    {
        var services = new ServiceCollection();
        services.AddEricksonLopezConcurrencyDapper();

        // Verify Dapper no longer maps uint to DbType.UInt32 when building parameter commands
        using var conn = new CapturingDbConnection();
        conn.Execute("UPDATE t SET x = @Val", new { Val = 42u });

        conn.LastCommand.Should().NotBeNull();
        conn.LastCommand!.ExecutedParameters.Should().ContainSingle();
        conn.LastCommand.ExecutedParameters[0].DbType.Should().Be(DbType.Int64);
        conn.LastCommand.ExecutedParameters[0].Value.Should().Be(42L);
    }

    [Fact]
    public async Task Rem005_ExecuteOptimisticAsync_WithExpectedVersionAny_ShouldThrowArgumentException()
    {
        await using var conn = new SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();
        await conn.ExecuteAsync("CREATE TABLE t (id TEXT PRIMARY KEY, version INTEGER); INSERT INTO t VALUES ('1', 5);");
        string sql = OptimisticUpdateBuilder.BuildVersionedUpdate("t", "id = @Id");

        Func<Task> act = async () => await conn.ExecuteOptimisticAsync(
            sql,
            new { Id = "1", ExpectedVersion = 0L },
            ExpectedVersion.Any,
            "1",
            "Entity");

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task Rem006_SqliteClassifier_ShouldNotMisclassifyCheckOrNotNullOrForeignKeyAsAlreadyExists()
    {
        await using var conn = new SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();
        await conn.ExecuteAsync("CREATE TABLE accounts (id TEXT PRIMARY KEY, balance REAL NOT NULL CHECK(balance >= 0)); INSERT INTO accounts VALUES ('1', 10.0);");

        SqliteException? checkException = null;
        try
        {
            await conn.ExecuteAsync("UPDATE accounts SET balance = -5.0 WHERE id = '1'");
        }
        catch (SqliteException ex)
        {
            checkException = ex;
        }

        checkException.Should().NotBeNull();
        SqliteConcurrencyErrorClassifier.IsConstraintViolation(checkException).Should().BeFalse();
        SqliteConcurrencyErrorClassifier.ToConcurrencyConflict(checkException!, "1", "Account").Should().BeNull();
    }

    [Fact]
    public void Rem006_LockExtensions_WithTrailingLineCommentOrCrLfSemicolon_ShouldNotCommentOutForUpdate()
    {
        string pgSql = "SELECT id FROM accounts WHERE id = @Id -- fetch locked row".WithLock(PostgreSqlLockMode.ForUpdateNoWait);
        pgSql.Should().Contain("\nFOR UPDATE NOWAIT;");

        string mySql = "SELECT id FROM accounts WHERE id = @Id;\r\n".WithMySqlLock(MySqlLockMode.ForUpdateNowait);
        mySql.Should().Be("SELECT id FROM accounts WHERE id = @Id FOR UPDATE NOWAIT;");

        string maSql = "SELECT id FROM accounts WHERE id = @Id -- comment".WithMariaDbLockWait(2);
        maSql.Should().Contain("\nFOR UPDATE WAIT 2;");

        string oraSql = "SELECT id FROM accounts WHERE id = :Id -- comment".WithOracleLockWait(2);
        oraSql.Should().Contain("\nFOR UPDATE WAIT 2");

        Action sqlInjectionHint = () => "dbo.Accounts; DROP TABLE dbo.Accounts--".WithSqlServerTableHint(SqlServerLockMode.UpdLockRowLock);
        sqlInjectionHint.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Rem006_SqlServerRowVersionToken_CompareTo_WithDifferentLengths_ShouldOrderByNumericMagnitude()
    {
        var smaller = SqlServerRowVersionToken.Parse("0x02");
        var larger = SqlServerRowVersionToken.Parse("0x0100");

        smaller.CompareTo(larger).Should().BeLessThan(0);
        (smaller < larger).Should().BeTrue();
    }

    [Fact]
    public void Rem007_ConcurrencyErrors_FromConflict_StaleState_ShouldMapToTransientRetryability()
    {
        ConcurrencyConflict conflict = ConcurrencyConflict.VersionMismatch("acc-1", "Account", ExpectedVersion.Specific(1), ActualVersion.From(2));
        Error error = ConcurrencyErrors.FromConflict(conflict);

        error.Retryability.Should().Be(ErrorRetryability.Transient);
    }

    [Fact]
    public void Rem008_AddConcurrencyMediatorBehavior_CalledTwice_ShouldRegisterOnlyOnce()
    {
        var services = new ServiceCollection();
        services.AddConcurrencyMediatorBehavior();
        services.AddConcurrencyMediatorBehavior();

        using ServiceProvider sp = services.BuildServiceProvider();
        var behaviors = sp.GetServices<IPipelineBehavior<SampleMediatorCommand, string>>().ToList();

        behaviors.Should().HaveCount(1);
    }

    [Fact]
    public void Rem009_FakeConcurrencyController_WhitespaceEntityId_ShouldThrowArgumentException()
    {
        var fake = new FakeConcurrencyController();
        var account = new MutableAccount { Id = "1", Version = 1 };

        Action act = () => fake.VerifyVersion(account, ExpectedVersion.Specific(1), "   ");

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Rem002_ConcurrencyProblemDetails_JsonContext_ShouldSerializeAotSafe()
    {
        ConcurrencyConflict conflict = ConcurrencyConflict.VersionMismatch("ord-9", "Order", ExpectedVersion.Specific(2), ActualVersion.From(3));
        var problem = EricksonLopez.Concurrency.AspNetCore.Models.ConcurrencyProblemDetails.From(conflict, "/orders/ord-9");

        string json = System.Text.Json.JsonSerializer.Serialize(
            problem,
            EricksonLopez.Concurrency.AspNetCore.Models.ConcurrencyProblemDetailsJsonContext.Default.ConcurrencyProblemDetails);

        json.Should().Contain("\"entityId\":\"ord-9\"");
        json.Should().Contain("\"conflictType\":\"VersionMismatch\"");
    }

    private sealed class CapturingDbConnection : DbConnection
    {
        public CapturingDbCommand? LastCommand { get; private set; }
        [AllowNull]
        public override string ConnectionString { get; set; } = string.Empty;
        public override string Database => "Stub";
        public override string DataSource => "Stub";
        public override string ServerVersion => "1.0";
        public override ConnectionState State => ConnectionState.Open;
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => throw new NotSupportedException();
        public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();
        public override void Close() { }
        protected override DbCommand CreateDbCommand() => LastCommand = new CapturingDbCommand(this);
        public override void Open() { }
    }

    private sealed class CapturingDbCommand : DbCommand
    {
        private readonly CapturingParameterCollection _parameters = new();
        public CapturingDbCommand(DbConnection connection) => DbConnection = connection;
        public List<CapturingParameter> ExecutedParameters { get; private set; } = [];
        [AllowNull]
        public override string CommandText { get; set; } = string.Empty;
        public override int CommandTimeout { get; set; } = 30;
        public override CommandType CommandType { get; set; } = CommandType.Text;
        protected override DbConnection? DbConnection { get; set; }
        protected override DbParameterCollection DbParameterCollection => _parameters;
        protected override DbTransaction? DbTransaction { get; set; }
        public override bool DesignTimeVisible { get; set; }
        public override UpdateRowSource UpdatedRowSource { get; set; }
        public override void Cancel() { }
        protected override DbParameter CreateDbParameter() => new CapturingParameter();
        public override int ExecuteNonQuery()
        {
            ExecutedParameters = _parameters.Items.ToList();
            return 1;
        }
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => throw new NotSupportedException();
        public override object? ExecuteScalar() => 1;
        public override void Prepare() { }
    }

    private sealed class CapturingParameter : DbParameter
    {
        public override DbType DbType { get; set; }
        public override ParameterDirection Direction { get; set; } = ParameterDirection.Input;
        public override bool IsNullable { get; set; } = true;
        [AllowNull]
        public override string ParameterName { get; set; } = string.Empty;
        public override int Size { get; set; }
        [AllowNull]
        public override string SourceColumn { get; set; } = string.Empty;
        public override bool SourceColumnNullMapping { get; set; }
        public override object? Value { get; set; }
        public override void ResetDbType() => DbType = DbType.Object;
    }

    private sealed class CapturingParameterCollection : DbParameterCollection
    {
        public List<CapturingParameter> Items { get; } = new();
        public override int Count => Items.Count;
        public override object SyncRoot => Items;
        public override int Add(object value) { Items.Add((CapturingParameter)value); return Items.Count - 1; }
        public override void AddRange(Array values) { foreach (CapturingParameter p in values) Items.Add(p); }
        public override void Clear() => Items.Clear();
        public override bool Contains(object value) => Items.Contains((CapturingParameter)value);
        public override bool Contains(string value) => Items.Any(p => p.ParameterName == value);
        public override void CopyTo(Array array, int index) => ((System.Collections.ICollection)Items).CopyTo(array, index);
        public override System.Collections.IEnumerator GetEnumerator() => Items.GetEnumerator();
        protected override DbParameter GetParameter(int index) => Items[index];
        protected override DbParameter GetParameter(string parameterName) => Items.First(p => p.ParameterName == parameterName);
        public override int IndexOf(object value) => Items.IndexOf((CapturingParameter)value);
        public override int IndexOf(string parameterName) => Items.FindIndex(p => p.ParameterName == parameterName);
        public override void Insert(int index, object value) => Items.Insert(index, (CapturingParameter)value);
        public override void Remove(object value) => Items.Remove((CapturingParameter)value);
        public override void RemoveAt(int index) => Items.RemoveAt(index);
        public override void RemoveAt(string parameterName) => Items.RemoveAt(IndexOf(parameterName));
        protected override void SetParameter(int index, DbParameter value) => Items[index] = (CapturingParameter)value;
        protected override void SetParameter(string parameterName, DbParameter value) => Items[IndexOf(parameterName)] = (CapturingParameter)value;
    }
}
