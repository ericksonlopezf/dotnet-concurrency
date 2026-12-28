// Copyright © Erickson Lopez. MIT License.
using System;
using AwesomeAssertions;
using EricksonLopez.Concurrency.Dapper.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EricksonLopez.Concurrency.Dapper.Tests;

public sealed class DapperConcurrencyServiceCollectionExtensionsTests
{
    [Fact]
    public void AddEricksonLopezConcurrencyDapper_ValidServices_ShouldRegisterTypeHandlerAndOverrideBuiltInUInt32Maps()
    {
        var services = new ServiceCollection();
        IServiceCollection result = services.AddEricksonLopezConcurrencyDapper();

        result.Should().BeSameAs(services);
        global::Dapper.SqlMapper.HasTypeHandler(typeof(uint)).Should().BeTrue();

        using var conn = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        conn.Open();
        global::Dapper.SqlMapper.Execute(conn, "CREATE TABLE t_uint (id INTEGER PRIMARY KEY, v BIGINT, vn BIGINT);");
        uint nonNullVersion = uint.MaxValue;
        uint? nullableVersion = 123u;
        global::Dapper.SqlMapper.Execute(conn, "INSERT INTO t_uint (id, v, vn) VALUES (1, @V, @VN);", new { V = nonNullVersion, VN = nullableVersion });
        uint loaded = global::Dapper.SqlMapper.QuerySingle<uint>(conn, "SELECT v FROM t_uint WHERE id = 1 AND v = @V AND vn = @VN;", new { V = nonNullVersion, VN = nullableVersion });
        loaded.Should().Be(uint.MaxValue);
    }

    [Fact]
    public void AddEricksonLopezConcurrencyDapper_NullServices_ShouldThrowArgumentNullException()
    {
        IServiceCollection nullServices = null!;
        Action act = () => nullServices.AddEricksonLopezConcurrencyDapper();

        act.Should().Throw<ArgumentNullException>()
            .WithParameterName("services");
    }
}
