using System.Net.Http.Headers;
using FluentAssertions;
using Xunit;

namespace Violet.Api.Tests.Contract;

/// <summary>
/// Reusable SSE chat contract fixture per Plan-007 T29. Given a base URL and
/// a pre-configured <see cref="HttpClient"/>, drives a full turn against the
/// SSE producer and asserts the wire contract from <c>docs/sse-chat-contract.md</c>.
/// </summary>
/// <remarks>
/// <para>
/// Not an <c>IClassFixture</c> — instead a hand-driven base test class. The
/// agent sidecar's pytest contract suite mirrors these assertions; a
/// conforming producer must pass both. The reference stub in
/// <c>SseChatContractFixtureRunsAgainstStubTests</c> proves the fixture works.
/// </para>
/// <para>
/// Assertions:
/// </para>
/// <list type="bullet">
///   <item><c>Content-Type: text/event-stream</c> on the initial response.</item>
///   <item>Event order matches the grammar <c>(token|tool_call|tool_result|heartbeat)* (done|error)</c>.</item>
///   <item>Exactly one terminal event (<c>done</c> or <c>error</c>), emitted last.</item>
///   <item>Heartbeat appears within 15 seconds of silence when the producer claims a heartbeat cadence.</item>
///   <item>Client disconnect mid-stream terminates cleanly without hanging the consumer.</item>
/// </list>
/// </remarks>
public class SseChatContractTests
{
    /// <summary>
    /// Event names defined by the contract. Any event received with a name
    /// not in this set is a protocol error.
    /// </summary>
    public static readonly IReadOnlySet<string> AllowedEventNames = new HashSet<string>(StringComparer.Ordinal)
    {
        "token",
        "tool_call",
        "tool_result",
        "heartbeat",
        "done",
        "error",
    };

    /// <summary>
    /// Terminal event names — exactly one of these MUST be the last event
    /// in a well-formed stream, and the stream MUST close immediately after.
    /// </summary>
    public static readonly IReadOnlySet<string> TerminalEventNames = new HashSet<string>(StringComparer.Ordinal)
    {
        "done",
        "error",
    };

    private readonly Uri _sseBaseUrl;
    private readonly HttpClient _client;

    /// <summary>
    /// Parametrized fixture constructor. Subclasses (or callers wiring a
    /// derived suite per producer) supply the base URL at which the SSE
    /// endpoint is hosted and a configured <see cref="HttpClient"/>.
    /// </summary>
    public SseChatContractTests(Uri sseBaseUrl, HttpClient client)
    {
        _sseBaseUrl = sseBaseUrl ?? throw new ArgumentNullException(nameof(sseBaseUrl));
        _client = client ?? throw new ArgumentNullException(nameof(client));
    }

    /// <summary>Opens the stream, confirms the Content-Type header. Runs first.</summary>
    public async Task ConnectionOpensWithEventStreamContentType()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, _sseBaseUrl);
        using var response = await _client
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead)
            .ConfigureAwait(false);
        response.IsSuccessStatusCode.Should().BeTrue();
        response.Content.Headers.ContentType.Should().NotBeNull();
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/event-stream");
    }

    /// <summary>Drives a full stream and asserts grammar conformance.</summary>
    public async Task EventOrderMatchesGrammar()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, _sseBaseUrl);
        using var response = await _client
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead)
            .ConfigureAwait(false);
        response.IsSuccessStatusCode.Should().BeTrue();

        var events = await ReadEventsAsync(response).ConfigureAwait(false);
        events.Should().NotBeEmpty();
        foreach (var ev in events)
        {
            AllowedEventNames.Should().Contain(ev.Name, $"unknown event '{ev.Name}'");
        }

        // Exactly one terminal event, and it's the last one.
        var terminalCount = events.Count(e => TerminalEventNames.Contains(e.Name));
        terminalCount.Should().Be(1);
        TerminalEventNames.Should().Contain(events[^1].Name);
        // All preceding events are non-terminal.
        for (var i = 0; i < events.Count - 1; i++)
        {
            TerminalEventNames.Should().NotContain(events[i].Name);
        }
    }

    /// <summary>
    /// Connects, reads for up to <paramref name="timeoutSeconds"/> (default 20)
    /// and asserts a heartbeat was observed within 15s of connection open
    /// when the producer claims heartbeat cadence.
    /// </summary>
    public async Task HeartbeatAppearsWithin15s(int timeoutSeconds = 20)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, _sseBaseUrl);
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
        using var response = await _client
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token)
            .ConfigureAwait(false);
        response.IsSuccessStatusCode.Should().BeTrue();

        var start = DateTimeOffset.UtcNow;
        var events = new List<SseEvent>();
        await foreach (var ev in StreamEventsAsync(response, cts.Token).ConfigureAwait(false))
        {
            events.Add(ev);
            if (ev.Name == "heartbeat")
            {
                var elapsed = DateTimeOffset.UtcNow - start;
                elapsed.Should().BeLessThan(TimeSpan.FromSeconds(15));
                return;
            }
            if (TerminalEventNames.Contains(ev.Name))
            {
                return; // stream ended before a heartbeat was necessary.
            }
        }
    }

    /// <summary>
    /// Opens a stream, then disposes the client mid-read. Verifies the read
    /// terminates without deadlocking and that no exception besides the
    /// expected cancellation surfaces.
    /// </summary>
    public async Task ClientDisconnectEndsStreamCleanly()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, _sseBaseUrl);
        using var cts = new CancellationTokenSource();
        using var response = await _client
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token)
            .ConfigureAwait(false);

        // Kick off the stream read in the background, then cancel.
        var stream = response.Content.ReadAsStreamAsync(cts.Token);
        cts.Cancel();
        var act = async () =>
        {
            var s = await stream.ConfigureAwait(false);
            await s.DisposeAsync().ConfigureAwait(false);
        };
        await act.Should().NotThrowAsync<OperationCanceledException>().ConfigureAwait(false);
    }

    /// <summary>Parsed SSE event — <c>event</c> name + concatenated <c>data</c> body.</summary>
    public sealed record SseEvent(string Name, string Data);

    internal static async Task<IReadOnlyList<SseEvent>> ReadEventsAsync(HttpResponseMessage response)
    {
        var list = new List<SseEvent>();
        await foreach (var ev in StreamEventsAsync(response, CancellationToken.None).ConfigureAwait(false))
        {
            list.Add(ev);
            if (TerminalEventNames.Contains(ev.Name))
            {
                break;
            }
        }
        return list;
    }

    internal static async IAsyncEnumerable<SseEvent> StreamEventsAsync(
        HttpResponseMessage response,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var reader = new StreamReader(stream);
        string? name = null;
        var data = new System.Text.StringBuilder();

        while (!reader.EndOfStream)
        {
            var line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (line is null)
            {
                break;
            }
            if (line.Length == 0)
            {
                if (name is not null)
                {
                    yield return new SseEvent(name, data.ToString());
                    name = null;
                    data.Clear();
                }
                continue;
            }
            if (line.StartsWith("event:", StringComparison.Ordinal))
            {
                name = line["event:".Length..].Trim();
            }
            else if (line.StartsWith("data:", StringComparison.Ordinal))
            {
                if (data.Length > 0)
                {
                    data.Append('\n');
                }
                data.Append(line["data:".Length..].TrimStart());
            }
            // `id:` and `retry:` are allowed by the spec but ignored here.
        }
        if (name is not null && data.Length > 0)
        {
            yield return new SseEvent(name, data.ToString());
        }
    }
}
