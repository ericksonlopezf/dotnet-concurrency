// Copyright © Erickson Lopez. MIT License.
using System;
using System.Data;
using System.Globalization;

namespace EricksonLopez.Concurrency.PostgreSql;

/// <summary>
/// Provides overflow-checked ADO.NET parameter binding and reader hydration for PostgreSQL 32-bit unsigned
/// optimistic concurrency tokens (<c>uint</c> <c>RowVersion</c> / <see cref="XminConcurrencyToken"/>) mapped to <c>BIGINT</c> (<see cref="DbType.Int64"/>) or <c>xid</c>,
/// avoiding Npgsql's rejection of <see cref="DbType.UInt32"/>.
/// </summary>
public static class RowVersionTypeHandler
{
    /// <summary>
    /// Binds a 32-bit unsigned optimistic concurrency version onto <paramref name="parameter"/> as <see cref="DbType.Int64"/>.
    /// </summary>
    /// <param name="parameter">The target ADO.NET parameter.</param>
    /// <param name="value">The unsigned 32-bit row version.</param>
    /// <exception cref="ArgumentNullException"><paramref name="parameter"/> is <see langword="null"/>.</exception>
    public static void SetParameterValue(IDbDataParameter parameter, uint value)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        parameter.DbType = DbType.Int64;
        parameter.Value = (long)value;
    }

    /// <summary>
    /// Binds an <see cref="XminConcurrencyToken"/> onto <paramref name="parameter"/> as <see cref="DbType.Int64"/>.
    /// </summary>
    /// <param name="parameter">The target ADO.NET parameter.</param>
    /// <param name="token">The PostgreSQL xmin concurrency token.</param>
    /// <exception cref="ArgumentNullException"><paramref name="parameter"/> is <see langword="null"/>.</exception>
    public static void SetParameterValue(IDbDataParameter parameter, XminConcurrencyToken token) =>
        SetParameterValue(parameter, token.Xmin);

    /// <summary>
    /// Parses a PostgreSQL scalar value (<c>uint</c>, <c>long</c>, <c>int</c>, <c>short</c>, or numeric string) into an overflow-checked <see cref="uint"/>.
    /// </summary>
    /// <param name="value">The raw database column value.</param>
    /// <returns>The validated 32-bit unsigned row version.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidCastException"><paramref name="value"/> is <see cref="DBNull"/> or cannot be converted to <see cref="uint"/>.</exception>
    /// <exception cref="FormatException"><paramref name="value"/> is a non-integral floating-point/decimal number or an invalid numeric string.</exception>
    /// <exception cref="OverflowException"><paramref name="value"/> is negative or exceeds <see cref="uint.MaxValue"/>.</exception>
    public static uint ParseUInt32(object value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (value is DBNull)
        {
            throw new InvalidCastException("Cannot convert DBNull to non-nullable UInt32 row version.");
        }

        return value switch
        {
            uint u => u,
            long l => checked((uint)l),
            int i => checked((uint)i),
            short s => checked((uint)s),
            byte b => b,
            ulong ul => checked((uint)ul),
            decimal dec => dec == decimal.Truncate(dec)
                ? decimal.ToUInt32(dec)
                : throw new FormatException($"Cannot convert fractional decimal '{dec.ToString(CultureInfo.InvariantCulture)}' to UInt32 row version."),
            double d => double.IsInteger(d)
                ? checked((uint)d)
                : throw new FormatException($"Cannot convert non-integral double '{d.ToString(CultureInfo.InvariantCulture)}' to UInt32 row version."),
            float f => float.IsInteger(f)
                ? checked((uint)f)
                : throw new FormatException($"Cannot convert non-integral float '{f.ToString(CultureInfo.InvariantCulture)}' to UInt32 row version."),
            string str => uint.Parse(str, NumberStyles.None, CultureInfo.InvariantCulture),
            _ => Convert.ToUInt32(value, CultureInfo.InvariantCulture)
        };
    }

    /// <summary>
    /// Parses a PostgreSQL scalar value into an <see cref="XminConcurrencyToken"/>.
    /// </summary>
    /// <param name="value">The raw database column value.</param>
    /// <returns>The hydrated <see cref="XminConcurrencyToken"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidCastException"><paramref name="value"/> is <see cref="DBNull"/> or cannot be converted to <see cref="uint"/>.</exception>
    /// <exception cref="FormatException"><paramref name="value"/> is a non-integral floating-point/decimal number or an invalid numeric string.</exception>
    /// <exception cref="OverflowException"><paramref name="value"/> is negative or exceeds <see cref="uint.MaxValue"/>.</exception>
    public static XminConcurrencyToken ParseXminToken(object value) =>
        new(ParseUInt32(value));
}
