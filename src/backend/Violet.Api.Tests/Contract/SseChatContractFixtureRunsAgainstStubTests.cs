using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Violet.Api.Tests.Contract;

/// <summary>
/// Reference stub exercising <see cref="SseChatContractTests"/>. Plan-007 T29.
/// A scripted in-process SSE endpoint emits a fixed, grammar-compliant event
/// sequence; the fixture's runner asserts it passes every check. Proves the
/// fixture is usable before plan-001's Python sidecar lands its own producer.
/// </summary>
public class SseChatContractFixtureRunsAgainstStubTests : IAsyncLifetime
{
    private IHost? _host;
    private TestServer? _server;

    public async Task InitializeAsync()
    {
        _host = await new HostBuilder()
            .ConfigureWebHost(web =>
            {
                web.UseTestServer();
                web.ConfigureServices(services => services.AddRouting());
                web.Configure(app =>
                {
                    app.UseRouting();
                    app.UseEndpoints(endpoints =>
                    {
                        endpoints.MapPost("/sse", ScriptedSseHandler);
                        endpoints.MapPost("/sse-heartbeat", HeartbeatSseHandler);
                    });
                });
            })
            .StartAsync();
        _server = _host.GetTestServer();
    }

    public async Task DisposeAsync()
    {
        if (_host is not null)
        {
            await _host.StopAsync();
            _host.Dispose();
        }
    }

    [Fact]
    public async Task Stub_Emits_EventStream_Content_Type()
    {
        var client = _server!.CreateClient();
        var tests = new SseChatContractTests(new Uri("/sse", UriKind.Relative), client);
        await tests.ConnectionOpensWithEventStreamContentType();
    }

    [Fact]
    public async Task Stub_EventOrder_Satisfies_Grammar()
    {
        var client = _server!.CreateClient();
        var tests = new SseChatContractTests(new Uri("/sse", UriKind.Relative), client);
        await tests.EventOrderMatchesGrammar();
    }

    [Fact]
    public async Task Stub_Heartbeat_Endpoint_Emits_Heartbeat_Quickly()
    {
        var client = _server!.CreateClient();
        var tests = new SseChatContractTests(new Uri("/sse-heartbeat", UriKind.Relative), client);
        await tests.HeartbeatAppearsWithin15s(timeoutSeconds: 5);
    }

    private static async Task ScriptedSseHandler(HttpContext context)
    {
        context.Response.Headers.ContentType = "text/event-stream";
        context.Response.Headers.CacheControl = "no-cache";
        await context.Response.Body.FlushAsync(context.RequestAborted);

        await WriteEventAsync(context, "token", "{\"delta\":\"Hello\"}");
        await WriteEventAsync(context, "token", "{\"delta\":\" world\"}");
        await WriteEventAsync(context, "tool_call",
            "{\"id\":\"tc-1\",\"name\":\"noop\",\"arguments\":{}}");
        await WriteEventAsync(context, "tool_result",
            "{\"id\":\"tc-1\",\"ok\":true,\"summary\":\"noop\"}");
        await WriteEventAsync(context, "heartbeat", "{}");
        await WriteEventAsync(context, "done",
            "{\"messageId\":\"018fabcd-1234-7abc-9def-123456789012\"}");
    }

    private static async Task HeartbeatSseHandler(HttpContext context)
    {
        context.Response.Headers.ContentType = "text/event-stream";
        await context.Response.Body.FlushAsync(context.RequestAborted);

        await WriteEventAsync(context, "heartbeat", "{}");
        await WriteEventAsync(context, "done",
            "{\"messageId\":\"018fabcd-2222-7abc-9def-123456789012\"}");
    }

    private static async Task WriteEventAsync(HttpContext context, string name, string data)
    {
        var payload = $"event: {name}\ndata: {data}\n\n";
        var bytes = System.Text.Encoding.UTF8.GetBytes(payload);
        await context.Response.Body.WriteAsync(bytes, context.RequestAborted);
        await context.Response.Body.FlushAsync(context.RequestAborted);
    }
}
