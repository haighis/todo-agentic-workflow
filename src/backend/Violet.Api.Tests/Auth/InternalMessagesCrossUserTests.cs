using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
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
/// Plan-006 T39: <c>POST /internal/messages</c> — called with a valid bearer
/// and <c>X-Acting-User-Id</c> — must return 200 when the conversation
/// belongs to the acting user and 403 otherwise. Both branches are the same
/// HTTP surface; the ownership check inside the stub endpoint is what
/// differentiates them.
/// </summary>
public class InternalMessagesCrossUserTests : IClassFixture<VioletWebAppFactory>
{
    private const string Bearer = "test-token-must-be-at-least-32-chars-long!!";

    private readonly VioletWebAppFactory _factory;

    public InternalMessagesCrossUserTests(VioletWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Conversation_Owned_By_ActingUser_Returns_200()
    {
        var (alice, _, aliceConversation, _) = await SeedAsync();
        _factory.SignInAs(null);
        using var client = _factory.CreateClient();

        using var response = await client.SendAsync(
            BuildRequest(aliceConversation.Id, alice.Id));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Conversation_Owned_By_Other_User_Returns_403()
    {
        var (_, bob, aliceConversation, _) = await SeedAsync();
        _factory.SignInAs(null);
        using var client = _factory.CreateClient();

        using var response = await client.SendAsync(
            BuildRequest(aliceConversation.Id, bob.Id));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    private async Task<(User Alice, User Bob, Conversation AliceConvo, Conversation BobConvo)> SeedAsync()
    {
        var alice = User.Create("Alice", $"alice-{Guid.NewGuid():N}@example.com", "UTC");
        var bob = User.Create("Bob", $"bob-{Guid.NewGuid():N}@example.com", "UTC");

        using var scope = _factory.Services.CreateScope();
        _factory.SignInAs(null);
        var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
        db.Users.AddRange(alice, bob);
        await db.SaveChangesAsync();

        _factory.SignInAs(alice.Id);
        var aliceConvo = Conversation.Start(alice.Id, TestClock.DefaultNow);
        db.Conversations.Add(aliceConvo);
        await db.SaveChangesAsync();

        _factory.SignInAs(bob.Id);
        var bobConvo = Conversation.Start(bob.Id, TestClock.DefaultNow);
        db.Conversations.Add(bobConvo);
        await db.SaveChangesAsync();

        return (alice, bob, aliceConvo, bobConvo);
    }

    private static HttpRequestMessage BuildRequest(Guid conversationId, Guid actingUserId)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/internal/messages")
        {
            Content = JsonContent.Create(new { conversationId }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Bearer);
        request.Headers.Add(AgentServiceAuthenticationHandler.ActingUserHeader, actingUserId.ToString());
        return request;
    }
}
