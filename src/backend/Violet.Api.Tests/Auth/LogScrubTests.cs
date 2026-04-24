using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Violet.Api.Auth;
using Violet.Api.Tests.Infrastructure;
using Violet.Domain.Conversations;
using Violet.Domain.Users;
using Violet.Infrastructure.Persistence;
using Violet.Testing;
using Xunit;

namespace Violet.Api.Tests.Auth;

/// <summary>
/// Plan-006 T41: driving a request with an <c>Authorization: Bearer &lt;token&gt;</c>
/// through <c>/internal/messages</c> must not emit the token value into any
/// log event. The <c>X-Acting-User-Id</c> header is a pure audit field and
/// IS allowed to appear.
/// </summary>
public class LogScrubTests
{
    private const string SensitiveToken = "log-scrub-sentinel-token-over-32-chars-xyz";

    [Fact]
    public async Task Logging_Pipeline_Does_Not_Leak_Bearer_Token()
    {
        var sink = new InMemoryLogSink();

        // Override the shared Serilog.Log.Logger so every log event fans out
        // into our sink. Violet.Api's Program.cs calls UseSerilog which sets
        // this same static hook; swapping it after the host boots is the
        // simplest way to intercept every event without redefining the
        // bootstrap pipeline.
        var previousLogger = Log.Logger;
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Verbose()
            .Enrich.FromLogContext()
            .WriteTo.Sink(sink)
            .CreateLogger();

        await using var factory = new VioletWebAppFactory();
        var configured = factory.WithWebHostBuilder(b =>
        {
            b.ConfigureAppConfiguration((_, cfg) =>
            {
                cfg.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Auth:AgentService:Token"] = SensitiveToken,
                });
            });
        });

        var alice = User.Create("Alice", $"alice-{Guid.NewGuid():N}@example.com", "UTC");
        Conversation convo;
        using (var scope = configured.Services.CreateScope())
        {
            factory.SignInAs(null);
            var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
            db.Users.Add(alice);
            await db.SaveChangesAsync();

            factory.SignInAs(alice.Id);
            convo = Conversation.Start(alice.Id, TestClock.DefaultNow);
            db.Conversations.Add(convo);
            await db.SaveChangesAsync();
        }

        factory.SignInAs(null);
        using var client = configured.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/internal/messages")
        {
            Content = JsonContent.Create(new { conversationId = convo.Id }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", SensitiveToken);
        request.Headers.Add(
            AgentServiceAuthenticationHandler.ActingUserHeader,
            alice.Id.ToString());

        using (await client.SendAsync(request)) { /* discard */ }

        try
        {
            var rendered = sink.Rendered();
            rendered.Should().NotContain(SensitiveToken,
                "the bearer token must never reach any log line; acting-user-id may and will");
        }
        finally
        {
            Log.Logger = previousLogger;
        }
    }

    private sealed class InMemoryLogSink : ILogEventSink
    {
        private readonly ConcurrentQueue<string> _events = new();

        public void Emit(LogEvent logEvent)
        {
            using var writer = new StringWriter();
            logEvent.RenderMessage(writer);
            _events.Enqueue(writer.ToString());
            // Also include each property's rendered value so we catch token
            // leaks that happen via structured destructuring rather than the
            // message template.
            foreach (var (_, value) in logEvent.Properties)
            {
                using var propWriter = new StringWriter();
                value.Render(propWriter);
                _events.Enqueue(propWriter.ToString());
            }
        }

        public string Rendered() => string.Join("\n", _events);
    }
}
