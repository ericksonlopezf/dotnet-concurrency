// Copyright © Erickson Lopez. MIT License.
using System;
using System.Data;
using AwesomeAssertions;
using Xunit;

namespace EricksonLopez.Concurrency.Dapper.Tests;

public sealed class UInt32BigIntTypeHandlerTests
{
    [Fact]
    public void SetValueAndParse_RoundTripsUInt32ViaInt64AndRejectsOutOfBoundsValues()
    {
        var handler = new UInt32BigIntTypeHandler();
        var parameter = new StubDbDataParameter();

        handler.SetValue(parameter, 42u);
        parameter.DbType.Should().Be(DbType.Int64);
        parameter.Value.Should().Be(42L);

        handler.Parse(42L).Should().Be(42u);
        handler.Parse(42).Should().Be(42u);
        handler.Parse((short)42).Should().Be(42u);
        handler.Parse((byte)42).Should().Be(42u);
        handler.Parse(42UL).Should().Be(42u);
        handler.Parse(42m).Should().Be(42u);
        handler.Parse(42.0d).Should().Be(42u);
        handler.Parse(42.0f).Should().Be(42u);
        handler.Parse(42u).Should().Be(42u);
        handler.Parse("42").Should().Be(42u);
        handler.Parse((long)uint.MaxValue).Should().Be(uint.MaxValue);

        Action nullParam = () => handler.SetValue(null!, 1u);
        nullParam.Should().Throw<ArgumentNullException>();

        Action nullVal = () => handler.Parse(null!);
        nullVal.Should().Throw<ArgumentNullException>();

        Action dbNullVal = () => handler.Parse(DBNull.Value);
        dbNullVal.Should().Throw<InvalidCastException>().WithMessage("*DBNull*");

        Action fractionalVal = () => handler.Parse(42.5m);
        fractionalVal.Should().Throw<FormatException>().WithMessage("*fractional decimal*");

        Action fractionalDouble = () => handler.Parse(42.5d);
        fractionalDouble.Should().Throw<FormatException>().WithMessage("*non-integral double*");

        Action fractionalFloat = () => handler.Parse(42.5f);
        fractionalFloat.Should().Throw<FormatException>().WithMessage("*non-integral float*");

        Action negDouble = () => handler.Parse(-1.0d);
        negDouble.Should().Throw<OverflowException>();

        Action negFloat = () => handler.Parse(-1.0f);
        negFloat.Should().Throw<OverflowException>();

        Action act = () => handler.Parse(-5L);
        act.Should().Throw<OverflowException>();

        Action negInt = () => handler.Parse(-1);
        negInt.Should().Throw<OverflowException>();

        Action negShort = () => handler.Parse((short)-1);
        negShort.Should().Throw<OverflowException>();

        Action overULong = () => handler.Parse(ulong.MaxValue);
        overULong.Should().Throw<OverflowException>();

        Action overMax = () => handler.Parse((long)uint.MaxValue + 1L);
        overMax.Should().Throw<OverflowException>();
    }
}
