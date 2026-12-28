// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Concurrency.Abstractions;
using EricksonLopez.Concurrency.DependencyInjection;
using EricksonLopez.Concurrency.Diagnostics;
using EricksonLopez.Mediator;

namespace EricksonLopez.Concurrency.Mediator;

/// <summary>
/// Represents an observability pipeline behavior intercepting <see cref="IConcurrencyAwareRequest"/> commands to track concurrency telemetry, distributed trace spans, and metric counters.
/// </summary>
/// <remarks>
/// <para>
/// Architectural Notice: This pipeline behavior focuses exclusively on observability and telemetry
/// (OpenTelemetry <c>concurrency.mediator.handle</c> activity tags and metric tracking). It does not automatically
/// verify or enforce entity version preconditions against persistent storage.
/// </para>
/// <para>
/// Optimistic version enforcement and CAS state transitions must be executed explicitly inside the request handler using an injected <see cref="IConcurrencyController"/>.
/// </para>
/// </remarks>
/// <typeparam name="TRequest">The request type being processed.</typeparam>
/// <typeparam name="TResponse">The response type returned by the downstream pipeline.</typeparam>
public sealed class ConcurrencyBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
{
    private readonly ConcurrencyOptions? _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConcurrencyBehavior{TRequest, TResponse}"/> class with default diagnostic behavior.
    /// </summary>
    public ConcurrencyBehavior()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ConcurrencyBehavior{TRequest, TResponse}"/> class configured with the specified <see cref="ConcurrencyOptions"/>.
    /// </summary>
    /// <param name="options">The concurrency options controlling diagnostic span tags and metric emission.</param>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <see langword="null"/>.</exception>
    public ConcurrencyBehavior(ConcurrencyOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
    }

    /// <summary>
    /// Intercepts the mediator request execution to record OpenTelemetry concurrency traces and duration metrics when enabled.
    /// </summary>
    /// <typeparam name="TNext">The value-type continuation representing the next step in the mediator pipeline.</typeparam>
    /// <param name="request">The incoming mediator request or command.</param>
    /// <param name="next">The next pipeline delegate to invoke.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests before and during pipeline execution.</param>
    /// <returns>
    /// A <see cref="ValueTask{TResult}"/> representing the asynchronous (or synchronously completed) operation.
    /// The result contains the <typeparamref name="TResponse"/> produced by the downstream pipeline.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> is <see langword="null"/>.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> has been cancelled.</exception>
    public async ValueTask<TResponse> Handle<TNext>(
        TRequest request,
        TNext next,
        CancellationToken cancellationToken)
        where TNext : struct, INext<TResponse>
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        cancellationToken.ThrowIfCancellationRequested();

        if (request is not IConcurrencyAwareRequest concurrencyRequest || _options is { EnableDiagnostics: false })
        {
            return await next.InvokeAsync().ConfigureAwait(false);
        }

        string requestName = typeof(TRequest).Name;
        using Activity? activity = ConcurrencyDiagnostics.ActivitySource.StartActivity("concurrency.mediator.handle");

        if (activity is not null && activity.IsAllDataRequested)
        {
            activity.SetTag("concurrency.request", requestName);
            if (_options?.RecordDetailedActivityTags != false)
            {
                if (concurrencyRequest.ExpectedVersion.HasValue)
                {
                    activity.SetTag("concurrency.expected_version", concurrencyRequest.ExpectedVersion.Value.ToString());
                }

                if (concurrencyRequest.ConcurrencyToken is not null)
                {
                    activity.SetTag("concurrency.expected_token", concurrencyRequest.ConcurrencyToken.Value);
                }
            }
        }

        long start = Stopwatch.GetTimestamp();
        TResponse response;
        try
        {
            response = await next.InvokeAsync().ConfigureAwait(false);
        }
        catch (ConcurrencyException ex)
        {
            RecordConflict(ex, start, activity, requestName);
            throw;
        }
        catch (Exception ex)
        {
            double failedMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            ConcurrencyDiagnostics.OperationDurationHistogram.Record(failedMs);
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            throw;
        }

        double elapsedMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        ConcurrencyDiagnostics.OperationDurationHistogram.Record(elapsedMs);
        activity?.SetStatus(ActivityStatusCode.Ok);

        return response;
    }

    private static void RecordConflict(
        ConcurrencyException ex,
        long startTimestamp,
        Activity? activity,
        string requestName)
    {
        double elapsedMs = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;
        ConcurrencyDiagnostics.OperationDurationHistogram.Record(elapsedMs);

        if (activity is not null)
        {
            activity.SetStatus(ActivityStatusCode.Error, ex.Message);
            if (activity.IsAllDataRequested)
            {
                activity.SetTag("concurrency.conflict", true);
            }
        }

        if (ex.Conflict is null)
        {
            ConcurrencyDiagnostics.ConflictsCounter.Add(1, new KeyValuePair<string, object?>("concurrency.request", requestName));
        }
    }
}
