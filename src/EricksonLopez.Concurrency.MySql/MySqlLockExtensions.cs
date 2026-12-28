// Copyright © Erickson Lopez. MIT License.
using System;

namespace EricksonLopez.Concurrency.MySql;

/// <summary>
/// Provides extension methods for appending MySQL locking clauses to query strings.
/// </summary>
public static class MySqlLockExtensions
{
    /// <summary>
    /// Appends the appropriate MySQL locking clause to the specified SELECT query.
    /// </summary>
    /// <param name="sqlQuery">The base SQL select query.</param>
    /// <param name="lockMode">The MySQL lock mode to append.</param>
    /// <returns>The modified query with the locking clause attached.</returns>
    /// <exception cref="ArgumentException"><paramref name="sqlQuery"/> is <see langword="null"/>, whitespace, or consists solely of semicolons.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="lockMode"/> is not a valid <see cref="MySqlLockMode"/>.</exception>
    public static string WithMySqlLock(this string sqlQuery, MySqlLockMode lockMode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sqlQuery);

        string clause = lockMode switch
        {
            MySqlLockMode.ForUpdate => "FOR UPDATE",
            MySqlLockMode.ForUpdateNowait => "FOR UPDATE NOWAIT",
            MySqlLockMode.ForUpdateSkipLocked => "FOR UPDATE SKIP LOCKED",
            MySqlLockMode.ForShare => "FOR SHARE",
            _ => throw new ArgumentOutOfRangeException(nameof(lockMode), lockMode, "Unsupported MySQL lock mode.")
        };

        string trimmed = TrimTrailingSemicolonsAndWhitespace(sqlQuery, nameof(sqlQuery));
        string separator = HasTrailingLineComment(trimmed) ? "\n" : " ";
        return $"{trimmed}{separator}{clause};";
    }

    private static string TrimTrailingSemicolonsAndWhitespace(string sql, string paramName)
    {
        int end = sql.Length - 1;
        while (end >= 0 && (char.IsWhiteSpace(sql[end]) || sql[end] == ';'))
        {
            end--;
        }

        if (end < 0)
        {
            throw new ArgumentException("SQL statement cannot consist solely of semicolons or whitespace.", paramName);
        }

        return sql[..(end + 1)];
    }

    private static bool HasTrailingLineComment(string trimmedSql)
    {
        int lastNewLine = trimmedSql.LastIndexOf('\n');
        ReadOnlySpan<char> lastLine = lastNewLine >= 0 ? trimmedSql.AsSpan(lastNewLine + 1) : trimmedSql.AsSpan();
        bool inSingleQuote = false;
        for (int i = 0; i < lastLine.Length; i++)
        {
            char c = lastLine[i];
            if (c == '\'')
            {
                inSingleQuote = !inSingleQuote;
            }
            else if (!inSingleQuote && c == '-' && i + 1 < lastLine.Length && lastLine[i + 1] == '-')
            {
                return true;
            }
        }

        return false;
    }
}
