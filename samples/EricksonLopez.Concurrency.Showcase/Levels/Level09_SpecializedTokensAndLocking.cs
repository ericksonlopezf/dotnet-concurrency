// Copyright © Erickson Lopez. MIT License.
using System;
using System.Globalization;
using System.Threading.Tasks;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.MariaDb;
using EricksonLopez.Concurrency.MySql;
using EricksonLopez.Concurrency.Oracle;
using EricksonLopez.Concurrency.PostgreSql;
using EricksonLopez.Concurrency.SqlServer;
using Npgsql;

namespace EricksonLopez.Concurrency.Showcase.Levels;

public sealed class Level09_SpecializedTokensAndLocking : ILevel
{
    public int LevelNumber => 9;

    public string Title => "Specialized Tokens & Pessimistic Locking Hints";

    Task ILevel.RunAsync() => RunAsync();
    public static Task RunAsync()
    {
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine("\n===============================================================================");
        Console.WriteLine(" LEVEL 09: SPECIALIZED TOKENS & DIALECT LOCKING CLAUSES");
        Console.WriteLine("===============================================================================");
        Console.ResetColor();

        // PART 1: Native Engine-Specific Tokens
        Console.WriteLine("\n--- Part 1: Engine-Specific Tokens ---");

        // 1. PostgreSQL xmin token (uint 32-bit transaction id) & RowVersionTypeHandler
        var xminToken = XminConcurrencyToken.From(987654321);
        XminConcurrencyToken parsedXmin = XminConcurrencyToken.Parse("987654322");
        uint rawXmin = xminToken;
        XminConcurrencyToken implicitXmin = 987654323u;
        Console.WriteLine($"[PostgreSQL] XminConcurrencyToken: Value='{xminToken.Value}', Kind='{xminToken.TokenKind}', Empty={XminConcurrencyToken.None.IsEmpty}, Compare={xminToken < parsedXmin}, Implicit={rawXmin}/{implicitXmin.Xmin}");

        var npgsqlParam = new NpgsqlParameter { ParameterName = "@ExpectedXmin" };
        RowVersionTypeHandler.SetParameterValue(npgsqlParam, 987654321u);
        uint hydratedUInt = RowVersionTypeHandler.ParseUInt32(npgsqlParam.Value!);
        RowVersionTypeHandler.SetParameterValue(npgsqlParam, xminToken);
        XminConcurrencyToken hydratedXmin = RowVersionTypeHandler.ParseXminToken(npgsqlParam.Value!);
        Console.WriteLine($"[PostgreSQL] RowVersionTypeHandler: DbType={npgsqlParam.DbType}, ParseUInt32={hydratedUInt}, ParseXminToken={hydratedXmin}");

        // 2. SQL Server ROWVERSION token (8-byte binary)
        var rowVersionToken = SqlServerRowVersionToken.Parse("0x00000000000007D1");
        var spanRowVersionToken = new SqlServerRowVersionToken(rowVersionToken.ToByteArray().AsSpan());
        Console.WriteLine($"[SQL Server] SqlServerRowVersionToken: Value='{rowVersionToken.Value}', Kind='{rowVersionToken.TokenKind}', Equal={rowVersionToken == spanRowVersionToken}, NoneEmpty={SqlServerRowVersionToken.None.IsEmpty}");

        // 3. Oracle ORA_ROWSCN token (64-bit System Change Number)
        var oracleScnToken = OracleRowScnToken.Parse("184467440737");
        var nextOracleScn = new OracleRowScnToken(184467440738);
        Console.WriteLine($"[Oracle]     OracleRowScnToken: Value='{oracleScnToken.Value}', Kind='{oracleScnToken.TokenKind}', Empty={OracleRowScnToken.None.IsEmpty}, Ordered={oracleScnToken < nextOracleScn}");

        // 4. ConcurrencyVersion.Next() — untyped overload (GAP 8)
        var baseVersion = new ConcurrencyVersion(7);
        ConcurrencyVersion nextVersion = baseVersion.Next();
        Console.WriteLine($"[ConcurrencyVersion] Untyped .Next(): {baseVersion.Value} -> {nextVersion.Value}");

        // PART 2: Pessimistic Locking Clauses & Query Hints
        Console.WriteLine("\n--- Part 2: Pessimistic Locking Clauses and Hints ---");

        // PostgreSQL — all 5 lock modes documented
        string pgQuery = "SELECT id, status FROM orders WHERE id = @Id"
            .WithLock(PostgreSqlLockMode.ForUpdateSkipLocked);
        Console.WriteLine($"[PostgreSQL] ForUpdateSkipLocked:\n    {pgQuery}");

        string pgShareQuery = "SELECT id, balance FROM accounts WHERE id = @Id"
            .WithLock(PostgreSqlLockMode.ForShare);
        Console.WriteLine($"[PostgreSQL] ForShare:\n    {pgShareQuery}");

        string pgNoKeyQuery = "SELECT id, status FROM orders WHERE id = @Id"
            .WithLock(PostgreSqlLockMode.ForNoKeyUpdate);
        Console.WriteLine($"[PostgreSQL] ForNoKeyUpdate:\n    {pgNoKeyQuery}");
        Console.WriteLine($"[PostgreSQL] ForUpdateNoWait clause: {PostgreSqlLockMode.ForUpdateNoWait.ToSqlClause()}");

        // SQL Server (all 5 modes)
        string sqlServerQuery = "orders"
            .WithSqlServerTableHint(SqlServerLockMode.UpdLockRowLockNowait);
        string sqlServerReadPast = "orders".WithSqlServerTableHint(SqlServerLockMode.UpdLockRowLockReadPast);
        string sqlServerXLock = "orders".WithSqlServerTableHint(SqlServerLockMode.XLockRowLockNowait);
        Console.WriteLine($"[SQL Server] WithSqlServerTableHint (UPDLOCK, NOWAIT):\n    SELECT * FROM {sqlServerQuery} WHERE id = @Id;");
        Console.WriteLine($"[SQL Server] Additional hints: {sqlServerReadPast} | {sqlServerXLock}");

        // MySQL (all 4 modes)
        string mySqlQuery = "SELECT id, total FROM orders WHERE id = @Id"
            .WithMySqlLock(MySqlLockMode.ForUpdateNowait);
        string mySqlSkip = "SELECT id FROM orders".WithMySqlLock(MySqlLockMode.ForUpdateSkipLocked);
        string mySqlShare = "SELECT id FROM orders".WithMySqlLock(MySqlLockMode.ForShare);
        Console.WriteLine($"[MySQL]      WithMySqlLock (NOWAIT):\n    {mySqlQuery} | {mySqlSkip} | {mySqlShare}");

        // MariaDB (all 4 modes + wait)
        string mariaDbQuery = "SELECT id, total FROM orders WHERE id = @Id"
            .WithMariaDbLockWait(5);
        string mariaDbShare = "SELECT id FROM orders".WithMariaDbLock(MariaDbLockMode.LockInShareMode);
        Console.WriteLine($"[MariaDB]    WithMariaDbLockWait (5s):\n    {mariaDbQuery} | {mariaDbShare}");

        // Oracle (all 3 modes + wait)
        string oracleQuery = "SELECT id, total FROM orders WHERE id = @Id"
            .WithOracleLockWait(10);
        string oracleSkip = "SELECT id FROM orders".WithOracleLock(OracleLockMode.ForUpdateSkipLocked);
        Console.WriteLine($"[Oracle]     WithOracleLockWait (10s):\n    {oracleQuery} | {oracleSkip}");

        return Task.CompletedTask;
    }
}
