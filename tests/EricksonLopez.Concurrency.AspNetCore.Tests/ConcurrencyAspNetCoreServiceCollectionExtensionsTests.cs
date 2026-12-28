// Copyright © Erickson Lopez. MIT License.
using System;
using AwesomeAssertions;
using EricksonLopez.Concurrency.AspNetCore.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EricksonLopez.Concurrency.AspNetCore.Tests;

public sealed class ConcurrencyAspNetCoreServiceCollectionExtensionsTests
{
    [Fact]
    public void AddConcurrencyAspNetCore_ValidServices_ShouldRegisterProblemDetailsAndJsonContextIdempotently()
    {
        var services = new ServiceCollection();
        IServiceCollection result = services.AddConcurrencyAspNetCore();
        services.AddConcurrencyAspNetCore();

        result.Should().BeSameAs(services);
        services.Should().Contain(sd => sd.ServiceType == typeof(Microsoft.AspNetCore.Http.IProblemDetailsService));

        using ServiceProvider sp = services.BuildServiceProvider();
        var jsonOptions = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions>>().Value;
        jsonOptions.SerializerOptions.TypeInfoResolverChain.Should().NotBeEmpty();
        jsonOptions.SerializerOptions.TypeInfoResolverChain[0].GetType().Name.Should().Be("ConcurrencyProblemDetailsJsonContext");
        int count = 0;
        foreach (var resolver in jsonOptions.SerializerOptions.TypeInfoResolverChain)
        {
            if (resolver.GetType().Name == "ConcurrencyProblemDetailsJsonContext")
            {
                count++;
            }
        }

        count.Should().Be(1);
    }

    [Fact]
    public void AddConcurrencyAspNetCore_NullServices_ShouldThrowArgumentNullException()
    {
        IServiceCollection nullServices = null!;
        Action act = () => nullServices.AddConcurrencyAspNetCore();

        act.Should().Throw<ArgumentNullException>()
            .WithParameterName("services");
    }
}
