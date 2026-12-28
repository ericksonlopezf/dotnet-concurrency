// Copyright © Erickson Lopez. MIT License.
using System;
using EricksonLopez.Concurrency.AspNetCore.Models;
using Microsoft.Extensions.DependencyInjection;

namespace EricksonLopez.Concurrency.AspNetCore.DependencyInjection;

/// <summary>
/// Provides extension methods for registering ASP.NET Core concurrency integration services.
/// </summary>
public static class ConcurrencyAspNetCoreServiceCollectionExtensions
{
    /// <summary>
    /// Registers ASP.NET Core concurrency integration dependencies and Native AOT JSON metadata into the specified <see cref="IServiceCollection"/>.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>The <see cref="IServiceCollection"/> instance so that calls can be chained.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> is <see langword="null"/>.</exception>
    public static IServiceCollection AddConcurrencyAspNetCore(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddProblemDetails();
        services.ConfigureHttpJsonOptions(static options =>
        {
            if (!options.SerializerOptions.TypeInfoResolverChain.Contains(ConcurrencyProblemDetailsJsonContext.Default))
            {
                options.SerializerOptions.TypeInfoResolverChain.Insert(0, ConcurrencyProblemDetailsJsonContext.Default);
            }
        });
        return services;
    }
}
