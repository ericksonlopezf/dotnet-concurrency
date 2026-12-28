// Copyright © Erickson Lopez. MIT License.
using System;
using System.Threading.Tasks;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.MariaDb;
using EricksonLopez.Concurrency.MySql;
using EricksonLopez.Concurrency.Oracle;
using EricksonLopez.Concurrency.PostgreSql;
using EricksonLopez.Concurrency.Result;
using EricksonLopez.Concurrency.Sqlite;
using EricksonLopez.Concurrency.SqlServer;
using EricksonLopez.Result;
using Microsoft.Data.Sqlite;
using Npgsql;

namespace EricksonLopez.Concurrency.Showcase.Levels;

public sealed class Level06_ErrorHandlingAndClassification : ILevel
{
    public int LevelNumber => 6;

    public string Title => "Error Handling & DB Classification (PostgreSQL, SQL Server, etc.)";

    Task ILevel.RunAsync() => RunAsync();
    public static Task RunAsync()
    {
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine("\n===============================================================================");
        Console.WriteLine(" LEVEL 06: ERROR HANDLING, EXCEPTION HIERARCHY & DATABASE CLASSIFICATION MATRIX");
        Console.WriteLine("===============================================================================");
        Console.ResetColor();

        // 1. Database Error Classification Matrix
        Console.WriteLine("\n[1] PostgreSQL Error Classifier (Npgsql):");
        var pgSerializationEx = new PostgresException("could not serialize access due to concurrent update", "ERROR", "ERROR", "40001");
        var pgDeadlockEx = new PostgresException("deadlock detected", "ERROR", "ERROR", "40P01");
        var pgLockUnavailableEx = new PostgresException("could not obtain lock on row in relation", "ERROR", "ERROR", "55P03");
        var pgUniqueEx = new PostgresException("duplicate key value violates unique constraint", "ERROR", "ERROR", "23505");

        Console.WriteLine($"    - SQLSTATE 40001 -> IsSerializationFailure: {PostgreSqlConcurrencyErrorClassifier.IsSerializationFailure(pgSerializationEx)}, IsTransient: {PostgreSqlConcurrencyErrorClassifier.IsTransient(pgSerializationEx)}");
        Console.WriteLine($"    - SQLSTATE 40P01 -> IsDeadlock:             {PostgreSqlConcurrencyErrorClassifier.IsDeadlock(pgDeadlockEx)}, IsTransient: {PostgreSqlConcurrencyErrorClassifier.IsTransient(pgDeadlockEx)}");
        Console.WriteLine($"    - SQLSTATE 55P03 -> IsLockNotAvailable:     {PostgreSqlConcurrencyErrorClassifier.IsLockNotAvailable(pgLockUnavailableEx)}");
        Console.WriteLine($"    - SQLSTATE 23505 -> IsUniqueViolation:      {PostgreSqlConcurrencyErrorClassifier.IsUniqueViolation(pgUniqueEx)}");

        ConcurrencyConflict? pgConflict = PostgreSqlConcurrencyErrorClassifier.ToConcurrencyConflict(pgSerializationEx, "ORDER-500", "OrderAggregate");
        if (pgConflict is not null)
        {
            Error err = ConcurrencyErrors.FromConflict(pgConflict);
            Console.WriteLine($"    -> Mapped to Error: Code={err.Code}, Type={err.Type}, Retryability={err.Retryability}");
        }

        Console.WriteLine("\n[2] Microsoft SQL Server Error Classifier (SqlServerErrorClassifier):");
        bool ssDeadlock = SqlServerErrorClassifier.IsDeadlock(null);
        bool ssSer = SqlServerErrorClassifier.IsSerializationFailure(null);
        bool ssUnique = SqlServerErrorClassifier.IsUniqueViolation(null);
        bool ssTransient = SqlServerErrorClassifier.IsTransient(new TimeoutException("SQL timeout"));
        ConcurrencyConflict? ssNonDb = SqlServerErrorClassifier.ToConcurrencyConflict(new InvalidOperationException("non-sql"), "ORD-1", "Order");
        Console.WriteLine($"    - IsDeadlock={ssDeadlock}, IsSerializationFailure={ssSer}, IsUniqueViolation={ssUnique}, TimeoutIsTransient={ssTransient}, NonDb={ssNonDb is null}");

        Console.WriteLine("\n[3] MySQL & MariaDB Error Classifier:");
        bool myTransient = MySqlConcurrencyErrorClassifier.IsTransient(new TimeoutException("MySQL timeout"));
        bool maTransient = MariaDbConcurrencyErrorClassifier.IsTransient(new TimeoutException("MariaDB timeout"));
        ConcurrencyConflict? myNonDb = MySqlConcurrencyErrorClassifier.ToConcurrencyConflict(new InvalidOperationException("non-mysql"), "ORD-2", "Order");
        ConcurrencyConflict? maNonDb = MariaDbConcurrencyErrorClassifier.ToConcurrencyConflict(new InvalidOperationException("non-mariadb"), "ORD-3", "Order");
        Console.WriteLine($"    - MySql TimeoutIsTransient={myTransient} (NonDb={myNonDb is null}), MariaDb TimeoutIsTransient={maTransient} (NonDb={maNonDb is null})");

        Console.WriteLine("\n[4] Oracle Error Classifier (OracleConcurrencyErrorClassifier):");
        bool oraDeadlock = OracleConcurrencyErrorClassifier.IsDeadlock(null);
        bool oraSer = OracleConcurrencyErrorClassifier.IsSerializationFailure(null);
        bool oraUnique = OracleConcurrencyErrorClassifier.IsUniqueViolation(null);
        bool oraTransient = OracleConcurrencyErrorClassifier.IsTransient(new TimeoutException("Oracle timeout"));
        ConcurrencyConflict? oraNonDb = OracleConcurrencyErrorClassifier.ToConcurrencyConflict(new InvalidOperationException("non-oracle"), "ORD-4", "Order");
        Console.WriteLine($"    - IsDeadlock={oraDeadlock}, IsSerializationFailure={oraSer}, IsUniqueViolation={oraUnique}, TimeoutIsTransient={oraTransient}, NonDb={oraNonDb is null}");

        Console.WriteLine("\n[5] SQLite Error Classifier:");
        var sqliteBusyEx = new SqliteException("database is locked", 5);
        var sqliteLockedEx = new SqliteException("table is locked", 6);
        var sqliteConstraintEx = new SqliteException("constraint failed", 19);

        Console.WriteLine($"    - SQLITE_BUSY (5)       -> IsBusy: {SqliteConcurrencyErrorClassifier.IsBusy(sqliteBusyEx)}, IsTransient: {SqliteConcurrencyErrorClassifier.IsTransient(sqliteBusyEx)}");
        Console.WriteLine($"    - SQLITE_LOCKED (6)     -> IsLocked: {SqliteConcurrencyErrorClassifier.IsLocked(sqliteLockedEx)}, IsTransient: {SqliteConcurrencyErrorClassifier.IsTransient(sqliteLockedEx)}");
        Console.WriteLine($"    - SQLITE_CONSTRAINT(19) -> IsConstraintViolation: {SqliteConcurrencyErrorClassifier.IsConstraintViolation(sqliteConstraintEx)}");

        ConcurrencyConflict? sqliteConflict = SqliteConcurrencyErrorClassifier.ToConcurrencyConflict(sqliteBusyEx, "ACC-100", "Account");
        if (sqliteConflict is not null)
        {
            Console.WriteLine($"    -> SQLite Conflict Record: {sqliteConflict.Message} [Classification: {sqliteConflict.Classification}]");
        }

        // 2. Exception Hierarchy Demonstration
        Console.WriteLine("\n[6] Concurrency Exception Hierarchy:");

        // A) ConcurrencyException with all constructors
        var sampleConflict = ConcurrencyConflict.VersionMismatch("ACC-900", "Account", ExpectedVersion.Specific(1), ActualVersion.From(2));
        var concurrencyEx = new ConcurrencyException(sampleConflict);
        var defaultConcurrencyEx = new ConcurrencyException();
        var messageConcurrencyEx = new ConcurrencyException("Explicit conflict message");
        var innerConcurrencyEx = new ConcurrencyException("Wrapped conflict", defaultConcurrencyEx);
        Console.WriteLine($"    - ConcurrencyException: Message='{concurrencyEx.Message}', Embedded Conflict Entity='{concurrencyEx.Conflict?.EntityId}', Wrapped='{innerConcurrencyEx.InnerException is not null}', Default='{defaultConcurrencyEx.Message}', Msg='{messageConcurrencyEx.Message}'");

        // B) ConcurrencyTokenMismatchException with all constructors
        var tokenMismatchEx = new ConcurrencyTokenMismatchException(ConcurrencyToken.From("token-a"), ConcurrencyToken.From("token-b"));
        var defaultTokenEx = new ConcurrencyTokenMismatchException();
        var msgTokenEx = new ConcurrencyTokenMismatchException("Token mismatch");
        var innerTokenEx = new ConcurrencyTokenMismatchException("Wrapped token mismatch", defaultTokenEx);
        Console.WriteLine($"    - ConcurrencyTokenMismatchException: Expected='{tokenMismatchEx.ExpectedToken?.Value}', Actual='{tokenMismatchEx.ActualToken?.Value}', Default='{defaultTokenEx.Message}', Msg='{msgTokenEx.Message}', Wrapped='{innerTokenEx.InnerException is not null}'");

        // C) ConcurrencyConfigurationException with all constructors
        var configEx = new ConcurrencyConfigurationException("Invalid resolution policy configured for aggregate root.");
        var defaultConfigEx = new ConcurrencyConfigurationException();
        var innerConfigEx = new ConcurrencyConfigurationException("Wrapped config error", defaultConfigEx);
        Console.WriteLine($"    - ConcurrencyConfigurationException: Message='{configEx.Message}', Default='{defaultConfigEx.Message}', Wrapped='{innerConfigEx.InnerException is not null}'");

        return Task.CompletedTask;
    }
}
