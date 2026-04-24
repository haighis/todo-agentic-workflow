using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Violet.Api.Auth;
using Violet.Api.Tests.Infrastructure;
using Violet.Domain.Conversations;
using Violet.Domain.Users;
using Violet.Infrastructure.Persistence;
using Violet.Testing;
using Xunit;

namespace Violet.Api.Tests.Auth;

/// <summary>
/// Plan-006 T40 — scheme scope enforcement:
/// <list type="bullet">
///   <item>AgentService bearer on <c>/api/v1/*</c> is rejected (cookie-only path).</item>
///   <item>Cookie on <c>/internal/*</c> is rejected (AgentService-only path).</item>
///   <item>Rotation overlap: the primary token AND <c>TokenNext</c> both
///         authenticate; a third value fails; after clearing
///         <c>TokenNext</c>, that second token also fails.</item>
/// </list>
/// </summary>
public class SchemeScopeTests : IClassFixture<VioletWebAppFactory>
{
    private const string Primary = "test-token-must-be-at-least-32-chars-long!!";

    private readonly VioletWebAppFactory _factory;

    public SchemeScopeTests(VioletWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task AgentService_Bearer_On_ApiV1_Is_Rejected()
    {
        // /api/v1/auth/whoami is a real path gated by cookie scheme.
        _factory.SignInAs(null);
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/whoami");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Primary);
        request.Headers.Add(
            AgentServiceAuthenticationHandler.ActingUserHeader,
            Guid.NewGuid().ToString());

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Cookie_On_Internal_Is_Rejected()
    {
        var userId = Guid.NewGuid();
        _factory.SignInAs(null);
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true,
        });

        using (var signIn = await client.PostAsync(
            $"/__test__/sign-in-cookie?userId={userId}", content: null))
        {
            signIn.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "/internal/messages")
        {
            Content = JsonContent.Create(new { conversationId = Guid.NewGuid() }),
        };
        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Primary_And_Next_Tokens_Both_Authenticate_While_Others_Fail()
    {
        const string Next = "rotation-next-token-also-over-32-chars-xyz";

        // Spin up a bespoke factory whose AgentService section configures both
        // a primary and a next token. Seed a User + Conversation so the stub
        // has something to check ownership against.
        await using var factory = new VioletWebAppFactory();
        factory.SignInAs(null);

        var configuredFactory = factory.WithWebHostBuilder(b =>
        {
            b.ConfigureAppConfiguration((_, cfg) =>
            {
                cfg.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Auth:AgentService:Token"] = Primary,
                    ["Auth:AgentService:TokenNext"] = Next,
                });
            });
        });

        var alice = User.Create("Alice", $"alice-{Guid.NewGuid():N}@example.com", "UTC");
        Conversation aliceConvo;
        using (var scope = configuredFactory.Services.CreateScope())
        {
            factory.SignInAs(null);
            var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
            db.Users.Add(alice);
            await db.SaveChangesAsync();

            factory.SignInAs(alice.Id);
            aliceConvo = Conversation.Start(alice.Id, TestClock.DefaultNow);
            db.Conversations.Add(aliceConvo);
            await db.SaveChangesAsync();
        }

        factory.SignInAs(null);
        using var client = configuredFactory.CreateClient();

        (await Call(client, Primary, alice.Id, aliceConvo.Id))
            .Should().Be(HttpStatusCode.OK, "primary token authenticates");
        (await Call(client, Next, alice.Id, aliceConvo.Id))
            .Should().Be(HttpStatusCode.OK, "rotation next token authenticates");
        (await Call(client, "not-a-valid-token-at-least-32-chars-long", alice.Id, aliceConvo.Id))
            .Should().Be(HttpStatusCode.Unauthorized, "unknown token fails");
    }

    [Fact]
    public async Task Clearing_TokenNext_Stops_Accepting_That_Value()
    {
        const string Next = "rotation-next-token-also-over-32-chars-xyz";

        // Phase 1: both accepted.
        await using var withNext = new VioletWebAppFactory();
        var withNextFactory = withNext.WithWebHostBuilder(b =>
        {
            b.ConfigureAppConfiguration((_, cfg) =>
            {
                cfg.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Auth:AgentService:Token"] = Primary,
                    ["Auth:AgentService:TokenNext"] = Next,
                });
            });
        });

        var alice = User.Create("Alice", $"alice-{Guid.NewGuid():N}@example.com", "UTC");
        Conversation convo;
        using (var scope = withNextFactory.Services.CreateScope())
        {
            withNext.SignInAs(null);
            var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
            db.Users.Add(alice);
            await db.SaveChangesAsync();

            withNext.SignInAs(alice.Id);
            convo = Conversation.Start(alice.Id, TestClock.DefaultNow);
            db.Conversations.Add(convo);
            await db.SaveChangesAsync();
        }

        withNext.SignInAs(null);
        using (var c1 = withNextFactory.CreateClient())
        {
            (await Call(c1, Next, alice.Id, convo.Id)).Should().Be(HttpStatusCode.OK);
        }

        // Phase 2: rebuild with TokenNext cleared — Next no longer authenticates.
        await using var cleared = new VioletWebAppFactory();
        var clearedFactory = cleared.WithWebHostBuilder(b =>
        {
            b.ConfigureAppConfiguration((_, cfg) =>
            {
                cfg.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Auth:AgentService:Token"] = Primary,
                    ["Auth:AgentService:TokenNext"] = "",
                });
            });
        });

        var alice2 = User.Create("Alice", $"alice2-{Guid.NewGuid():N}@example.com", "UTC");
        Conversation convo2;
        using (var scope = clearedFactory.Services.CreateScope())
        {
            cleared.SignInAs(null);
            var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
            db.Users.Add(alice2);
            await db.SaveChangesAsync();

            cleared.SignInAs(alice2.Id);
            convo2 = Conversation.Start(alice2.Id, TestClock.DefaultNow);
            db.Conversations.Add(convo2);
            await db.SaveChangesAsync();
        }

        cleared.SignInAs(null);
        using (var c2 = clearedFactory.CreateClient())
        {
            (await Call(c2, Next, alice2.Id, convo2.Id))
                .Should().Be(HttpStatusCode.Unauthorized, "TokenNext has been cleared");
            (await Call(c2, Primary, alice2.Id, convo2.Id))
                .Should().Be(HttpStatusCode.OK, "primary still accepted");
        }
    }

    private static async Task<HttpStatusCode> Call(
        HttpClient client, string bearer, Guid actingUserId, Guid conversationId)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/internal/messages")
        {
            Content = JsonContent.Create(new { conversationId }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        request.Headers.Add(AgentServiceAuthenticationHandler.ActingUserHeader, actingUserId.ToString());
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }
}
