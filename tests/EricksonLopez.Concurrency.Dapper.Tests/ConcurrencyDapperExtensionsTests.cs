// Copyright © Erickson Lopez. MIT License.
using System;
using System.Data;
using System.Diagnostics.Metrics;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using Dapper;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.Dapper;
using EricksonLopez.Concurrency.Diagnostics;
using Microsoft.Data.Sqlite;
using Xunit;

namespace EricksonLopez.Concurrency.Dapper.Tests;

public sealed class ConcurrencyDapperExtensionsTests : IDisposable
{
    private readonly SqliteConnection _connection;

    public ConcurrencyDapperExtensionsTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        _connection.Execute(@"
            CREATE TABLE products (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                version INTEGER NOT NULL,
                token TEXT NOT NULL
            );
            INSERT INTO products (id, name, version, token) VALUES ('prod-1', 'Laptop', 1, 'token-v1');
        ");
    }

    public void Dispose()
    {
        _connection.Dispose();
    }

    [Fact]
    public async Task ExecuteOptimisticAsync_WhenRowUpdated_ShouldReturnNullAndRecordSuccess()
    {
        long successCount = 0;
        string? recordedEntity = null;
        using var meterListener = new MeterListener();
        meterListener.InstrumentPublished = (inst, l) => { if (inst.Meter.Name == ConcurrencyDiagnostics.SourceName) l.EnableMeasurementEvents(inst); };
        meterListener.SetMeasurementEventCallback<long>((inst, measurement, tags, state) =>
        {
            if (inst.Name == "concurrency.successes")
            {
                string? entity = null;
                foreach (var tag in tags)
                {
                    if (tag.Key == "concurrency.entity_type") entity = tag.Value?.ToString();
                }
                if (entity == "Product")
                {
                    successCount += measurement;
                    recordedEntity = entity;
                }
            }
        });
        meterListener.Start();

        string sql = "UPDATE products SET name = @Name, version = version + 1 WHERE id = @Id AND version = @ExpectedVersion;";

        ConcurrencyConflict? conflict = await _connection.ExecuteOptimisticAsync(
            sql: sql,
            param: new { Name = "Laptop Pro", Id = "prod-1", ExpectedVersion = 1 },
            expectedVersion: ExpectedVersion.Specific(1),
            entityId: "prod-1",
            entityType: "Product");

        conflict.Should().BeNull();
        successCount.Should().BeGreaterThan(0);
        recordedEntity.Should().Be("Product");
    }

    [Fact]
    public async Task ExecuteOptimisticAsync_WhenNoRowUpdated_ShouldReturnConflictAndRecordConflict()
    {
        long conflictCount = 0;
        string? recordedType = null;
        using var meterListener = new MeterListener();
        meterListener.InstrumentPublished = (inst, l) => { if (inst.Meter.Name == ConcurrencyDiagnostics.SourceName) l.EnableMeasurementEvents(inst); };
        meterListener.SetMeasurementEventCallback<long>((inst, measurement, tags, state) =>
        {
            if (inst.Name == "concurrency.conflicts")
            {
                string? entity = null;
                string? conflictType = null;
                foreach (var tag in tags)
                {
                    if (tag.Key == "concurrency.entity_type") entity = tag.Value?.ToString();
                    if (tag.Key == "concurrency.conflict_type") conflictType = tag.Value?.ToString();
                }
                if (entity == "Product")
                {
                    conflictCount += measurement;
                    recordedType = conflictType;
                }
            }
        });
        meterListener.Start();

        string sql = "UPDATE products SET name = @Name, version = version + 1 WHERE id = @Id AND version = @ExpectedVersion;";

        // Stale expected version: 99
        ConcurrencyConflict? conflict = await _connection.ExecuteOptimisticAsync(
            sql: sql,
            param: new { Name = "Laptop Max", Id = "prod-1", ExpectedVersion = 99 },
            expectedVersion: ExpectedVersion.Specific(99),
            entityId: "prod-1",
            entityType: "Product");

        conflict.Should().NotBeNull();
        conflict!.ConflictType.Should().Be(ConcurrencyConflictType.VersionMismatch);
        conflict.EntityId.Should().Be("prod-1");
        conflict.EntityType.Should().Be("Product");
        conflict.ExpectedVersion.Should().Be(ExpectedVersion.Specific(99));
        conflict.Operation.Should().Be("ExecuteOptimisticUpdate");
        conflictCount.Should().BeGreaterThan(0);
        recordedType.Should().Be("VersionMismatch");
    }

    [Fact]
    public async Task ExecuteOptimisticAsync_WithTransactionAndOptions_ShouldWork()
    {
        using var tx = _connection.BeginTransaction();

        string sql = "UPDATE products SET name = @Name, version = version + 1 WHERE id = @Id AND version = @ExpectedVersion;";

        ConcurrencyConflict? conflict = await _connection.ExecuteOptimisticAsync(
            sql: sql,
            param: new { Name = "Laptop Tx", Id = "prod-1", ExpectedVersion = 1 },
            expectedVersion: ExpectedVersion.Specific(1),
            entityId: "prod-1",
            entityType: "Product",
            transaction: tx,
            commandTimeout: 30,
            commandType: CommandType.Text,
            cancellationToken: CancellationToken.None);

        conflict.Should().BeNull();
        tx.Commit();
    }

    [Fact]
    public async Task ExecuteOptimisticAsync_InvalidArguments_ShouldThrow()
    {
        var actNullConn = async () => await ConcurrencyDapperExtensions.ExecuteOptimisticAsync(
            null!, "UPDATE products SET version = 1", null, ExpectedVersion.Specific(1), "p1", "Product");
        await actNullConn.Should().ThrowAsync<ArgumentNullException>()
            .WithParameterName("connection");

        var actNullSql = async () => await _connection.ExecuteOptimisticAsync(
            null!, null, ExpectedVersion.Specific(1), "p1", "Product");
        await actNullSql.Should().ThrowAsync<ArgumentException>()
            .WithParameterName("sql");

        var actWhitespaceSql = async () => await _connection.ExecuteOptimisticAsync(
            "   ", null, ExpectedVersion.Specific(1), "p1", "Product");
        await actWhitespaceSql.Should().ThrowAsync<ArgumentException>()
            .WithParameterName("sql");
    }

    [Fact]
    public async Task ExecuteOptimisticTokenAsync_WhenRowUpdated_ShouldReturnNullAndRecordSuccess()
    {
        long successCount = 0;
        string? recordedEntity = null;
        using var meterListener = new MeterListener();
        meterListener.InstrumentPublished = (inst, l) => { if (inst.Meter.Name == ConcurrencyDiagnostics.SourceName) l.EnableMeasurementEvents(inst); };
        meterListener.SetMeasurementEventCallback<long>((inst, measurement, tags, state) =>
        {
            if (inst.Name == "concurrency.successes")
            {
                successCount += measurement;
                foreach (var tag in tags)
                {
                    if (tag.Key == "concurrency.entity_type") recordedEntity = tag.Value?.ToString();
                }
            }
        });
        meterListener.Start();

        var expectedToken = new ConcurrencyToken("token-v1", "Custom");
        string sql = "UPDATE products SET token = @NewToken WHERE id = @Id AND token = @ExpectedToken;";

        ConcurrencyConflict? conflict = await _connection.ExecuteOptimisticTokenAsync(
            sql: sql,
            param: new { NewToken = "token-v2", Id = "prod-1", ExpectedToken = "token-v1" },
            expectedToken: expectedToken,
            entityId: "prod-1",
            entityType: "Product");

        conflict.Should().BeNull();
        successCount.Should().BeGreaterThan(0);
        recordedEntity.Should().Be("Product");
    }

    [Fact]
    public async Task ExecuteOptimisticTokenAsync_WhenNoRowUpdated_ShouldReturnConflictAndRecordConflict()
    {
        long conflictCount = 0;
        string? recordedType = null;
        using var meterListener = new MeterListener();
        meterListener.InstrumentPublished = (inst, l) => { if (inst.Meter.Name == ConcurrencyDiagnostics.SourceName) l.EnableMeasurementEvents(inst); };
        meterListener.SetMeasurementEventCallback<long>((inst, measurement, tags, state) =>
        {
            if (inst.Name == "concurrency.conflicts")
            {
                conflictCount += measurement;
                foreach (var tag in tags)
                {
                    if (tag.Key == "concurrency.conflict_type") recordedType = tag.Value?.ToString();
                }
            }
        });
        meterListener.Start();

        var expectedToken = new ConcurrencyToken("token-stale", "Custom");
        string sql = "UPDATE products SET token = @NewToken WHERE id = @Id AND token = @ExpectedToken;";

        ConcurrencyConflict? conflict = await _connection.ExecuteOptimisticTokenAsync(
            sql: sql,
            param: new { NewToken = "token-v2", Id = "prod-1", ExpectedToken = "token-stale" },
            expectedToken: expectedToken,
            entityId: "prod-1",
            entityType: "Product");

        conflict.Should().NotBeNull();
        conflict!.ConflictType.Should().Be(ConcurrencyConflictType.TokenMismatch);
        conflict.EntityId.Should().Be("prod-1");
        conflict.EntityType.Should().Be("Product");
        conflict.ExpectedToken.Should().Be(expectedToken);
        conflict.Operation.Should().Be("ExecuteOptimisticTokenUpdate");
        conflictCount.Should().BeGreaterThan(0);
        recordedType.Should().Be("TokenMismatch");
    }

    [Fact]
    public async Task ExecuteOptimisticTokenAsync_WithTransactionAndOptions_ShouldWork()
    {
        using var tx = _connection.BeginTransaction();

        var expectedToken = new ConcurrencyToken("token-v1", "Custom");
        string sql = "UPDATE products SET token = @NewToken WHERE id = @Id AND token = @ExpectedToken;";

        ConcurrencyConflict? conflict = await _connection.ExecuteOptimisticTokenAsync(
            sql: sql,
            param: new { NewToken = "token-v2", Id = "prod-1", ExpectedToken = "token-v1" },
            expectedToken: expectedToken,
            entityId: "prod-1",
            entityType: "Product",
            transaction: tx,
            commandTimeout: 45,
            commandType: CommandType.Text,
            cancellationToken: CancellationToken.None);

        conflict.Should().BeNull();
        tx.Commit();
    }

    [Fact]
    public async Task ExecuteOptimisticTokenAsync_InvalidArguments_ShouldThrow()
    {
        var token = new ConcurrencyToken("token-1", "Custom");

        var actNullConn = async () => await ConcurrencyDapperExtensions.ExecuteOptimisticTokenAsync(
            null!, "UPDATE products SET token = 't2'", null, token, "p1", "Product");
        await actNullConn.Should().ThrowAsync<ArgumentNullException>()
            .WithParameterName("connection");

        var actNullSql = async () => await _connection.ExecuteOptimisticTokenAsync(
            null!, null, token, "p1", "Product");
        await actNullSql.Should().ThrowAsync<ArgumentException>()
            .WithParameterName("sql");

        var actWhitespaceSql = async () => await _connection.ExecuteOptimisticTokenAsync(
            "   ", null, token, "p1", "Product");
        await actWhitespaceSql.Should().ThrowAsync<ArgumentException>()
            .WithParameterName("sql");

        var actNullToken = async () => await _connection.ExecuteOptimisticTokenAsync(
            "UPDATE products SET token = 't2'", null, null!, "p1", "Product");
        await actNullToken.Should().ThrowAsync<ArgumentNullException>()
            .WithParameterName("expectedToken");
    }

    [Fact]
    public async Task ExecuteOptimisticAsync_WhenMultipleRowsAffected_ShouldThrowInvalidOperationException()
    {
        _connection.Execute("INSERT INTO products (id, name, version, token) VALUES ('prod-dup', 'Laptop', 1, 'token-v1');");

        string sql = "UPDATE products SET name = 'Updated' WHERE version = @ExpectedVersion;";

        var act = async () => await _connection.ExecuteOptimisticAsync(
            sql: sql,
            param: new { ExpectedVersion = 1 },
            expectedVersion: ExpectedVersion.Specific(1),
            entityId: "prod-1",
            entityType: "Product");

        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.WithMessage("Optimistic update affected 2 rows for entity 'prod-1' of type 'Product'. Expected exactly 1 row.");
    }

    [Fact]
    public async Task ExecuteOptimisticTokenAsync_WhenMultipleRowsAffected_ShouldThrowInvalidOperationException()
    {
        _connection.Execute("INSERT INTO products (id, name, version, token) VALUES ('prod-dup-token', 'Laptop', 1, 'token-v1');");

        string sql = "UPDATE products SET name = 'Updated' WHERE token = @ExpectedToken;";

        var act = async () => await _connection.ExecuteOptimisticTokenAsync(
            sql: sql,
            param: new { ExpectedToken = "token-v1" },
            expectedToken: new ConcurrencyToken("token-v1", "Custom"),
            entityId: "prod-1",
            entityType: "Product");

        var ex = await act.Should().ThrowAsync<InvalidOperationException>();
        ex.WithMessage("Optimistic update affected 2 rows for entity 'prod-1' of type 'Product'. Expected exactly 1 row.");
    }

    [Fact]
    public async Task ExecuteOptimisticAsync_ExpectedVersionAny_And_NegativeRowsAffected_ShouldThrowWithDiagnosticMessages()
    {
        Func<Task> anyAct = async () => await _connection.ExecuteOptimisticAsync(
            "UPDATE products SET name = 'X' WHERE id = 'prod-1';",
            null,
            ExpectedVersion.Any,
            "prod-1",
            "Product");
        await anyAct.Should().ThrowAsync<ArgumentException>()
            .WithParameterName("expectedVersion")
            .WithMessage("*ExpectedVersion.Any*");

        using var noCountConn = new FixedRowsAffectedDbConnection(-1);
        Func<Task> negVerAct = async () => await noCountConn.ExecuteOptimisticAsync(
            "UPDATE products SET name = 'X' WHERE id = 'prod-1' AND version = 1;",
            null,
            ExpectedVersion.Specific(1),
            "prod-1",
            "Product");
        await negVerAct.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*affected -1 rows*Ensure SET NOCOUNT OFF is active*");

        Func<Task> negTokAct = async () => await noCountConn.ExecuteOptimisticTokenAsync(
            "UPDATE products SET name = 'X' WHERE id = 'prod-1' AND token = 't1';",
            null,
            new ConcurrencyToken("t1", "Custom"),
            "prod-1",
            "Product");
        await negTokAct.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*affected -1 rows*Ensure SET NOCOUNT OFF is active*");
    }

    private sealed class FixedRowsAffectedDbConnection(int rows) : System.Data.Common.DbConnection
    {
        private string _connectionString = string.Empty;
        [System.Diagnostics.CodeAnalysis.AllowNull]
        public override string ConnectionString { get => _connectionString; set => _connectionString = value ?? string.Empty; }
        public override string Database => "Fake";
        public override string DataSource => "Fake";
        public override string ServerVersion => "1.0";
        public override ConnectionState State => ConnectionState.Open;
        public override void ChangeDatabase(string databaseName) { }
        public override void Close() { }
        public override void Open() { }
        protected override System.Data.Common.DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => throw new NotSupportedException();
        protected override System.Data.Common.DbCommand CreateDbCommand() => new FixedRowsAffectedDbCommand(this, rows);
    }

    private sealed class FixedRowsAffectedDbCommand(System.Data.Common.DbConnection connection, int rows) : System.Data.Common.DbCommand
    {
        private readonly FakeParamCollection _parameters = new();
        private string _commandText = string.Empty;
        [System.Diagnostics.CodeAnalysis.AllowNull]
        public override string CommandText { get => _commandText; set => _commandText = value ?? string.Empty; }
        public override int CommandTimeout { get; set; }
        public override CommandType CommandType { get; set; }
        public override bool DesignTimeVisible { get; set; }
        public override UpdateRowSource UpdatedRowSource { get; set; }
        protected override System.Data.Common.DbConnection? DbConnection { get; set; } = connection;
        protected override System.Data.Common.DbParameterCollection DbParameterCollection => _parameters;
        protected override System.Data.Common.DbTransaction? DbTransaction { get; set; }
        public override void Cancel() { }
        public override int ExecuteNonQuery() => rows;
        public override Task<int> ExecuteNonQueryAsync(CancellationToken cancellationToken) => Task.FromResult(rows);
        public override object? ExecuteScalar() => null;
        public override void Prepare() { }
        protected override System.Data.Common.DbParameter CreateDbParameter() => new FakeDbParam();
        protected override System.Data.Common.DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => throw new NotSupportedException();
    }

    private sealed class FakeDbParam : System.Data.Common.DbParameter
    {
        private string _parameterName = string.Empty;
        private string _sourceColumn = string.Empty;
        public override DbType DbType { get; set; }
        public override ParameterDirection Direction { get; set; }
        public override bool IsNullable { get; set; }
        [System.Diagnostics.CodeAnalysis.AllowNull]
        public override string ParameterName { get => _parameterName; set => _parameterName = value ?? string.Empty; }
        [System.Diagnostics.CodeAnalysis.AllowNull]
        public override string SourceColumn { get => _sourceColumn; set => _sourceColumn = value ?? string.Empty; }
        public override object? Value { get; set; }
        public override bool SourceColumnNullMapping { get; set; }
        public override int Size { get; set; }
        public override void ResetDbType() { }
    }

    private sealed class FakeParamCollection : System.Data.Common.DbParameterCollection
    {
        private readonly System.Collections.Generic.List<object> _items = new();
        public override int Count => _items.Count;
        public override object SyncRoot => _items;
        public override int Add(object value) { _items.Add(value); return _items.Count - 1; }
        public override void AddRange(Array values) { foreach (object v in values) _items.Add(v); }
        public override void Clear() => _items.Clear();
        public override bool Contains(object value) => _items.Contains(value);
        public override bool Contains(string value) => false;
        public override void CopyTo(Array array, int index) => ((System.Collections.ICollection)_items).CopyTo(array, index);
        public override System.Collections.IEnumerator GetEnumerator() => _items.GetEnumerator();
        public override int IndexOf(object value) => _items.IndexOf(value);
        public override int IndexOf(string parameterName) => -1;
        public override void Insert(int index, object value) => _items.Insert(index, value);
        public override void Remove(object value) => _items.Remove(value);
        public override void RemoveAt(int index) => _items.RemoveAt(index);
        public override void RemoveAt(string parameterName) { }
        protected override System.Data.Common.DbParameter GetParameter(int index) => (System.Data.Common.DbParameter)_items[index];
        protected override System.Data.Common.DbParameter GetParameter(string parameterName) => throw new NotSupportedException();
        protected override void SetParameter(int index, System.Data.Common.DbParameter value) => _items[index] = value;
        protected override void SetParameter(string parameterName, System.Data.Common.DbParameter value) => throw new NotSupportedException();
    }
}
