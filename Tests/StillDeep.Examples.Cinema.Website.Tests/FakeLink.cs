using StillDeep.Intelligence.Contracts.V1;
using Grpc.Core;

namespace StillDeep.Examples.Cinema.Website.Tests;

/// <summary>
/// Simulated contract link: one reply per named method, otherwise per request type, otherwise <c>UNIMPLEMENTED</c>; a stream
/// returns its lists in the order of the subscriptions (a drop between two), then waits forever (live link). Keeps each
/// request and its headers. No engine runs: the link returns what the contract promises.
/// </summary>
internal sealed class FakeLink : CallInvoker
{
    private readonly Dictionary<Type, Func<object, object>> _replies = [];
    private readonly Dictionary<string, Func<object, object>> _methods = new(StringComparer.Ordinal);
    private readonly Dictionary<Type, Queue<IReadOnlyList<object>>> _streams = [];
    private readonly Lock _gate = new();
    private readonly List<(object Request, Metadata Headers, string Method)> _calls = [];

    /// <summary>The first item of a stream waits until the screen has subscribed.</summary>
    public TaskCompletionSource Open { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Replies wait for it when it is set: a post that has not answered yet.</summary>
    public Task? Held { get; set; }

    public FakeLink Reply<TRequest, TResponse>(Func<TRequest, TResponse> reply)
        where TRequest : class
        where TResponse : class
    {
        _replies[typeof(TRequest)] = request => reply((TRequest)request);
        return this;
    }

    /// <summary>The post knows the store's time zone: eastern standard time, enough for the winter showings of these tests.</summary>
    public FakeLink OnStoreTime()
        => Reply<SessionClockRequest, SessionClock>(_ => new SessionClock { ZonesKnown = true, ServerZone = "America/Toronto", PostZone = "America/Toronto" })
            .Reply<SessionZoneRulesRequest, SessionZoneRulesResponse>(_ => new SessionZoneRulesResponse
            {
                Rules = { new SessionZoneRules { Zone = "America/Toronto", FirstUtcOffsetSeconds = -5 * 3600 } },
            });

    /// <summary>Reply of a named method (<c>CancelPayment</c>) when other methods take the same request type.</summary>
    public FakeLink Reply<TRequest, TResponse>(string method, Func<TRequest, TResponse> reply)
        where TRequest : class
        where TResponse : class
    {
        _methods[method] = request => reply((TRequest)request);
        return this;
    }

    /// <summary>One more stream, returned at the next subscription; a stream followed by another drops at the end of its list.</summary>
    public FakeLink Stream<TResponse>(params TResponse[] items)
        where TResponse : class
    {
        lock (_gate)
        {
            if (!_streams.TryGetValue(typeof(TResponse), out Queue<IReadOnlyList<object>>? queue))
            {
                queue = new Queue<IReadOnlyList<object>>();
                _streams[typeof(TResponse)] = queue;
            }
            queue.Enqueue([.. items]);
        }
        return this;
    }

    /// <summary>Requests received of one type, in order.</summary>
    public IReadOnlyList<T> Requests<T>()
    {
        lock (_gate)
        {
            return [.. _calls.Select(c => c.Request).OfType<T>()];
        }
    }

    /// <summary>Methods called (<c>CreateCart</c>, <c>CancelPayment</c>...), in order.</summary>
    public IReadOnlyList<string> Methods()
    {
        lock (_gate)
        {
            return [.. _calls.Select(c => c.Method)];
        }
    }

    /// <summary>Headers of the last request of one type.</summary>
    public Metadata HeadersOf<T>()
    {
        lock (_gate)
        {
            return _calls.Last(c => c.Request is T).Headers;
        }
    }

    public override TResponse BlockingUnaryCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request)
        => throw new NotSupportedException();

    public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request)
    {
        Keep(request, options, method.Name);
        Task<TResponse> answer;
        if (!_methods.TryGetValue(method.Name, out Func<object, object>? reply) && !_replies.TryGetValue(typeof(TRequest), out reply))
        {
            answer = Task.FromException<TResponse>(new RpcException(new Status(StatusCode.Unimplemented, "Not served.")));
        }
        else
        {
            try
            {
                answer = Task.FromResult((TResponse)reply(request));
            }
            catch (RpcException refused)
            {
                answer = Task.FromException<TResponse>(refused);
            }
        }
        if (Held is { } held) answer = AfterAsync(held, answer);
        return new AsyncUnaryCall<TResponse>(answer, Task.FromResult(new Metadata()), () => Status.DefaultSuccess, () => [], () => { });
    }

    private static async Task<T> AfterAsync<T>(Task held, Task<T> answer)
    {
        await held.ConfigureAwait(false);
        return await answer.ConfigureAwait(false);
    }

    public override AsyncServerStreamingCall<TResponse> AsyncServerStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request)
    {
        Keep(request, options, method.Name);
        IReadOnlyList<TResponse> items = [];
        bool live = true;
        lock (_gate)
        {
            if (_streams.TryGetValue(typeof(TResponse), out Queue<IReadOnlyList<object>>? queue) && queue.Count > 0)
            {
                items = [.. queue.Dequeue().Cast<TResponse>()];
                live = queue.Count == 0;
            }
        }
        return new AsyncServerStreamingCall<TResponse>(new Reader<TResponse>(items, live, Open.Task),
            Task.FromResult(new Metadata()), () => Status.DefaultSuccess, () => [], () => { });
    }

    public override AsyncClientStreamingCall<TRequest, TResponse> AsyncClientStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options)
        => throw new NotSupportedException();

    public override AsyncDuplexStreamingCall<TRequest, TResponse> AsyncDuplexStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options)
        => throw new NotSupportedException();

    private void Keep(object request, CallOptions options, string method)
    {
        lock (_gate)
        {
            _calls.Add((request, options.Headers ?? [], method));
        }
    }

    /// <summary>Stream of a list returned once <paramref name="open"/> completes; then it waits for the cancellation (live link) or ends (drop).</summary>
    private sealed class Reader<T>(IReadOnlyList<T> items, bool live, Task open) : IAsyncStreamReader<T>
    {
        private int _next = -1;

        public T Current => items[_next];

        public async Task<bool> MoveNext(CancellationToken cancellationToken)
        {
            if (_next + 1 < items.Count)
            {
                await open.WaitAsync(cancellationToken);
                _next++;
                return true;
            }
            if (live)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }
            return false;
        }
    }
}
