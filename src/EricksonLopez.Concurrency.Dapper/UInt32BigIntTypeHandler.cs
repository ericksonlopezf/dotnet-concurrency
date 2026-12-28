// Copyright © Erickson Lopez. MIT License.
using System;
using System.Data;
using System.Globalization;
using Dapper;

namespace EricksonLopez.Concurrency.Dapper;

/// <summary>
/// Maps C# <see cref="uint"/> optimistic concurrency counters (<c>RowVersion</c> / <c>xmin</c>) to SQL <c>BIGINT</c> (<see cref="DbType.Int64"/>)
/// with strict arithmetic overflow validation on hydration, preventing <see cref="DbType.UInt32"/> driver rejections.
/// </summary>
public sealed class UInt32BigIntTypeHandler : SqlMapper.TypeHandler<uint>
{
    /// <summary>
    /// Gets the shared singleton instance of <see cref="UInt32BigIntTypeHandler"/>.
    /// </summary>
    public static readonly UInt32BigIntTypeHandler Instance = new();

    /// <summary>
    /// Assigns the 32-bit unsigned concurrency value onto <paramref name="parameter"/> as <see cref="DbType.Int64"/>.
    /// </summary>
    /// <param name="parameter">The ADO.NET data parameter to configure.</param>
    /// <param name="value">The unsigned 32-bit concurrency value.</param>
    /// <exception cref="ArgumentNullException"><paramref name="parameter"/> is <see langword="null"/>.</exception>
    public override void SetValue(IDbDataParameter parameter, uint value)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        parameter.DbType = DbType.Int64;
        parameter.Value = (long)value;
    }

    /// <summary>
    /// Parses a database scalar value into a validated 32-bit unsigned concurrency version.
    /// </summary>
    /// <param name="value">The database column value to convert.</param>
    /// <returns>The parsed <see cref="uint"/> concurrency value.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidCastException"><paramref name="value"/> is <see cref="DBNull"/> or cannot be converted to <see cref="uint"/>.</exception>
    /// <exception cref="FormatException"><paramref name="value"/> is a non-integral floating-point/decimal number or an invalid numeric string.</exception>
    /// <exception cref="OverflowException"><paramref name="value"/> is negative or exceeds <see cref="uint.MaxValue"/>.</exception>
    public override uint Parse(object value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (value is DBNull)
        {
            throw new InvalidCastException("Cannot convert DBNull to non-nullable UInt32 concurrency version.");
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
                : throw new FormatException($"Cannot convert fractional decimal '{dec.ToString(CultureInfo.InvariantCulture)}' to UInt32 concurrency version."),
            double d => double.IsInteger(d)
                ? checked((uint)d)
                : throw new FormatException($"Cannot convert non-integral double '{d.ToString(CultureInfo.InvariantCulture)}' to UInt32 concurrency version."),
            float f => float.IsInteger(f)
                ? checked((uint)f)
                : throw new FormatException($"Cannot convert non-integral float '{f.ToString(CultureInfo.InvariantCulture)}' to UInt32 concurrency version."),
            string str => uint.Parse(str, NumberStyles.None, CultureInfo.InvariantCulture),
            _ => Convert.ToUInt32(value, CultureInfo.InvariantCulture)
        };
    }
}
