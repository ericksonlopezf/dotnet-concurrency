// Copyright © Erickson Lopez. MIT License.
using System;

namespace EricksonLopez.Concurrency.SqlServer;

/// <summary>
/// Provides extension methods for appending SQL Server table hints to SQL query strings.
/// </summary>
public static class SqlServerLockExtensions
{
    /// <summary>
    /// Validates <paramref name="tableName"/> against safe SQL identifier characters and appends the T-SQL <c>WITH (...)</c> lock hint for <paramref name="lockMode"/>.
    /// </summary>
    /// <param name="tableName">SQL Server table identifier containing only letters, digits, <c>_</c>, <c>.</c>, <c>[</c>, <c>]</c>, or <c>#</c>.</param>
    /// <param name="lockMode">Pessimistic row/update lock hint strategy emitted inside <c>WITH (...)</c>.</param>
    /// <returns>The <paramref name="tableName"/> followed by its corresponding <c>WITH (...)</c> hint clause.</returns>
    /// <exception cref="ArgumentException"><paramref name="tableName"/> is <see langword="null"/>, whitespace, or contains invalid SQL identifier characters.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="lockMode"/> is not a valid <see cref="SqlServerLockMode"/>.</exception>
    public static string WithSqlServerTableHint(this string tableName, SqlServerLockMode lockMode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tableName);
        ValidateTableIdentifier(tableName);

        string hint = lockMode switch
        {
            SqlServerLockMode.UpdLockRowLock => "WITH (UPDLOCK, ROWLOCK)",
            SqlServerLockMode.UpdLockRowLockNowait => "WITH (UPDLOCK, ROWLOCK, NOWAIT)",
            SqlServerLockMode.UpdLockRowLockReadPast => "WITH (UPDLOCK, ROWLOCK, READPAST)",
            SqlServerLockMode.XLockRowLock => "WITH (XLOCK, ROWLOCK)",
            SqlServerLockMode.XLockRowLockNowait => "WITH (XLOCK, ROWLOCK, NOWAIT)",
            _ => throw new ArgumentOutOfRangeException(nameof(lockMode), lockMode, "Unsupported SQL Server lock mode.")
        };

        return $"{tableName} {hint}";
    }

    private static void ValidateTableIdentifier(string tableName)
    {
        foreach (char c in tableName)
        {
            if (!char.IsLetterOrDigit(c) && c != '_' && c != '.' && c != '[' && c != ']' && c != '#')
            {
                throw new ArgumentException($"Table identifier '{tableName}' contains invalid or unsafe SQL characters.", nameof(tableName));
            }
        }
    }
}
