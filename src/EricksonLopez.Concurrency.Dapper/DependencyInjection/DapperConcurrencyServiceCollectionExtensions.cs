// Copyright © Erickson Lopez. MIT License.
using System;
using System.Threading;
using Microsoft.Extensions.DependencyInjection;

namespace EricksonLopez.Concurrency.Dapper.DependencyInjection;

/// <summary>
/// Provides extension methods for registering Dapper concurrency adapters into an <see cref="IServiceCollection"/>.
/// </summary>
public static class DapperConcurrencyServiceCollectionExtensions
{
    private static readonly Lock s_syncLock = new();

    /// <summary>
    /// Registers Dapper optimistic concurrency adapter services and configures <see cref="uint"/> to <c>BIGINT</c> parameter mapping.
    /// </summary>
    /// <remarks>
    /// Removes Dapper's built-in process-wide <see cref="uint"/> / <see cref="Nullable{T}"/> type map entries so <see cref="UInt32BigIntTypeHandler"/>
    /// is invoked for both query parameters and result hydration across providers such as Npgsql.
    /// </remarks>
    /// <param name="services">The <see cref="IServiceCollection"/> to add services to.</param>
    /// <returns>The <see cref="IServiceCollection"/> instance so that additional calls can be chained.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> is <see langword="null"/>.</exception>
    public static IServiceCollection AddEricksonLopezConcurrencyDapper(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        lock (s_syncLock)
        {
            global::Dapper.SqlMapper.RemoveTypeMap(typeof(uint));
            global::Dapper.SqlMapper.RemoveTypeMap(typeof(uint?));
            global::Dapper.SqlMapper.AddTypeHandler(UInt32BigIntTypeHandler.Instance);
        }

        return services;
    }
}
