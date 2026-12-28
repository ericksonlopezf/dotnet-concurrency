// Copyright © Erickson Lopez. MIT License.
using System;
using EricksonLopez.Mediator;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EricksonLopez.Concurrency.Mediator.DependencyInjection;

/// <summary>
/// Provides extension methods for registering the mediator concurrency pipeline behavior into an <see cref="IServiceCollection"/>.
/// </summary>
public static class ConcurrencyMediatorServiceCollectionExtensions
{
    /// <summary>
    /// Registers the <see cref="ConcurrencyBehavior{TRequest, TResponse}"/> open generic pipeline behavior in the service collection.
    /// </summary>
    /// <remarks>
    /// For Native AOT deployments where <c>TResponse</c> is a value type (such as <c>Result&lt;T&gt;</c>), prefer the closed-generic
    /// <see cref="AddConcurrencyMediatorBehavior{TRequest, TResponse}(IServiceCollection)"/> overload so the compiler statically roots the concrete specialization.
    /// </remarks>
    /// <param name="services">The <see cref="IServiceCollection"/> to add services to.</param>
    /// <returns>The <see cref="IServiceCollection"/> instance so that additional calls can be chained.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> is <see langword="null"/>.</exception>
    public static IServiceCollection AddConcurrencyMediatorBehavior(this IServiceCollection services)
    {
        services.TryAddEnumerable(ServiceDescriptor.Transient(typeof(IPipelineBehavior<,>), typeof(ConcurrencyBehavior<,>)));
        return services;
    }

    /// <summary>
    /// Registers a closed-generic <see cref="ConcurrencyBehavior{TRequest, TResponse}"/> pipeline behavior that is statically rooted for Native AOT compilation, including value-type responses such as <c>Result&lt;T&gt;</c>.
    /// </summary>
    /// <typeparam name="TRequest">The concrete request type implementing <see cref="IRequest{TResponse}"/>.</typeparam>
    /// <typeparam name="TResponse">The concrete response type returned by the request handler.</typeparam>
    /// <param name="services">The <see cref="IServiceCollection"/> to add services to.</param>
    /// <returns>The <see cref="IServiceCollection"/> instance so that additional calls can be chained.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> is <see langword="null"/>.</exception>
    public static IServiceCollection AddConcurrencyMediatorBehavior<TRequest, TResponse>(this IServiceCollection services)
        where TRequest : IRequest<TResponse>
    {
        services.TryAddEnumerable(ServiceDescriptor.Transient<IPipelineBehavior<TRequest, TResponse>, ConcurrencyBehavior<TRequest, TResponse>>());
        return services;
    }
}
