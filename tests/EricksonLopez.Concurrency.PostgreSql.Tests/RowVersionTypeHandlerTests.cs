// Copyright © Erickson Lopez. MIT License.
using System;
using System.Data;
using AwesomeAssertions;
using Npgsql;
using Xunit;

namespace EricksonLopez.Concurrency.PostgreSql.Tests;

public sealed class RowVersionTypeHandlerTests
{
    [Fact]
    public void SetParameterValueAndParseUInt32_HandlesMaxUInt32AndRejectsNegativeOrOverflowBigInt()
    {
        var param = new NpgsqlParameter();
        RowVersionTypeHandler.SetParameterValue(param, uint.MaxValue);

        param.DbType.Should().Be(DbType.Int64);
        param.Value.Should().Be((long)uint.MaxValue);

        RowVersionTypeHandler.ParseUInt32((long)uint.MaxValue).Should().Be(uint.MaxValue);
        RowVersionTypeHandler.ParseUInt32(42u).Should().Be(42u);
        RowVersionTypeHandler.ParseUInt32(42).Should().Be(42u);
        RowVersionTypeHandler.ParseUInt32((short)42).Should().Be(42u);
        RowVersionTypeHandler.ParseUInt32((byte)42).Should().Be(42u);
        RowVersionTypeHandler.ParseUInt32(42UL).Should().Be(42u);
        RowVersionTypeHandler.ParseUInt32(42m).Should().Be(42u);
        RowVersionTypeHandler.ParseUInt32(42.0d).Should().Be(42u);
        RowVersionTypeHandler.ParseUInt32(42.0f).Should().Be(42u);
        RowVersionTypeHandler.ParseXminToken("4294967295").Xmin.Should().Be(uint.MaxValue);

        var tokenParam = new NpgsqlParameter();
        RowVersionTypeHandler.SetParameterValue(tokenParam, new XminConcurrencyToken(99u));
        tokenParam.DbType.Should().Be(DbType.Int64);
        tokenParam.Value.Should().Be(99L);

        Action nullParam1 = () => RowVersionTypeHandler.SetParameterValue(null!, 1u);
        nullParam1.Should().Throw<ArgumentNullException>();

        Action nullParam2 = () => RowVersionTypeHandler.SetParameterValue(null!, new XminConcurrencyToken(1u));
        nullParam2.Should().Throw<ArgumentNullException>();

        Action nullVal = () => RowVersionTypeHandler.ParseUInt32(null!);
        nullVal.Should().Throw<ArgumentNullException>();

        Action dbNullVal = () => RowVersionTypeHandler.ParseUInt32(DBNull.Value);
        dbNullVal.Should().Throw<InvalidCastException>().WithMessage("*DBNull*");

        Action fractionalVal = () => RowVersionTypeHandler.ParseUInt32(12.34m);
        fractionalVal.Should().Throw<FormatException>().WithMessage("*fractional decimal*");

        Action fractionalDouble = () => RowVersionTypeHandler.ParseUInt32(12.34d);
        fractionalDouble.Should().Throw<FormatException>().WithMessage("*non-integral double*");

        Action fractionalFloat = () => RowVersionTypeHandler.ParseUInt32(12.34f);
        fractionalFloat.Should().Throw<FormatException>().WithMessage("*non-integral float*");

        Action negDouble = () => RowVersionTypeHandler.ParseUInt32(-1.0d);
        negDouble.Should().Throw<OverflowException>();

        Action negFloat = () => RowVersionTypeHandler.ParseUInt32(-1.0f);
        negFloat.Should().Throw<OverflowException>();

        Action negative = () => RowVersionTypeHandler.ParseUInt32(-1L);
        negative.Should().Throw<OverflowException>();

        Action negInt = () => RowVersionTypeHandler.ParseUInt32(-1);
        negInt.Should().Throw<OverflowException>();

        Action negShort = () => RowVersionTypeHandler.ParseUInt32((short)-1);
        negShort.Should().Throw<OverflowException>();

        Action overULong = () => RowVersionTypeHandler.ParseUInt32(ulong.MaxValue);
        overULong.Should().Throw<OverflowException>();

        Action overflow = () => RowVersionTypeHandler.ParseUInt32((long)uint.MaxValue + 1L);
        overflow.Should().Throw<OverflowException>();
    }
}
