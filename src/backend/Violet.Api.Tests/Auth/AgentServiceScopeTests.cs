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
/// Plan-006 T37: an <c>AgentService</c>-authenticated request carries
/// <see cref="ICurrentUser.Id"/> equal to the <c>X-Acting-User-Id</c> header,
/// so query filters and ownership stamping behave identically to a
/// cookie-authenticated user. Verified indirectly via the internal messages
/// stub, which only returns 200 if the acting-user actually owns the
/// conversation (the identity plumbing is therefore correct end-to-end).
/// </summary>
public class AgentServiceScopeTests : IClassFixture<VioletWebAppFactory>
{
    private readonly VioletWebAppFactory _factory;

    public AgentServiceScopeTests(VioletWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task AgentService_Scheme_Populates_CurrentUser_To_ActingUserId()
    {
        var alice = User.Create("Alice", $"alice-{Guid.NewGuid():N}@example.com", "UTC");
        Conversation convo;

        using (var scope = _factory.Services.CreateScope())
        {
            _factory.SignInAs(null);
            var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
            db.Users.Add(alice);
            await db.SaveChangesAsync();

            _factory.SignInAs(alice.Id);
            convo = Conversation.Start(alice.Id, TestClock.DefaultNow);
            db.Conversations.Add(convo);
            await db.SaveChangesAsync();
        }

        _factory.SignInAs(null);
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/internal/messages")
        {
            Content = JsonContent.Create(new { conversationId = convo.Id }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer", "test-token-must-be-at-least-32-chars-long!!");
        request.Headers.Add(
            AgentServiceAuthenticationHandler.ActingUserHeader,
            alice.Id.ToString());

        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK,
            "the scheme's principal drives ICurrentUser.Id and the ownership check must pass");
    }
}
