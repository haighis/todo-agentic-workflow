using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Violet.Api.Auth;
using Violet.Api.Tests.Infrastructure;
using Violet.Domain.Conversations;
using Violet.Domain.Enums;
using Violet.Domain.Todos;
using Violet.Domain.Users;
using Violet.Infrastructure.Persistence;
using Violet.Testing;
using Xunit;

/// <summary>
/// Plan-007 T29e — cross-user ownership checks on every Phase-5.5 endpoint.
/// Complements <c>InternalMessagesCrossUserTests</c> (which kept the Sprint-2
/// stub contract) and exercises context-fetch, score-nudges, and
/// weekly-review against two-user seeding.
/// </summary>
namespace Violet.Api.Tests.Auth;

public class InternalEndpointsCrossUserTests : IClassFixture<VioletWebAppFactory>
{
    private const string Bearer = "test-token-must-be-at-least-32-chars-long!!";

    private readonly VioletWebAppFactory _factory;

    public InternalEndpointsCrossUserTests(VioletWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Context_For_Other_Users_Conversation_Returns_403()
    {
        var (_, bob, aliceConvo, _) = await SeedAsync();
        using var client = _factory.CreateClient();

        using var request = new HttpRequestMessage(
            HttpMethod.Get, $"/internal/conversations/{aliceConvo.Id}/context");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Bearer);
        request.Headers.Add(AgentServiceAuthenticationHandler.ActingUserHeader, bob.Id.ToString());

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Context_For_Own_Conversation_Returns_200_With_User_And_Messages()
    {
        var (alice, _, aliceConvo, _) = await SeedAsync();

        // Seed one message so the context has a non-empty transcript.
        using (var scope = _factory.Services.CreateScope())
        {
            _factory.SignInAs(alice.Id);
            var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
            var convo = await db.Conversations
                .IgnoreQueryFilters()
                .SingleAsync(c => c.Id == aliceConvo.Id);
            convo.AppendMessage(MessageRole.User, "hello", TestClock.DefaultNow);
            await db.SaveChangesAsync();
        }
        _factory.SignInAs(null);

        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(
            HttpMethod.Get, $"/internal/conversations/{aliceConvo.Id}/context");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Bearer);
        request.Headers.Add(AgentServiceAuthenticationHandler.ActingUserHeader, alice.Id.ToString());

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var doc = await response.Content.ReadFromJsonAsync<JsonElement>();
        doc.GetProperty("user").GetProperty("id").GetGuid().Should().Be(alice.Id);
        doc.GetProperty("today").GetProperty("overdue").GetArrayLength().Should().Be(0);
        doc.GetProperty("messages").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task ScoreNudges_For_Other_Users_Todo_Returns_403()
    {
        var (_, bob, _, _) = await SeedAsync();

        // Seed a TodoItem owned by Alice.
        Guid aliceTodoId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
            var alice = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.DisplayName == "Alice");
            _factory.SignInAs(alice.Id);
            var todo = TodoItem.Create(alice.Id, "drink water");
            db.TodoItems.Add(todo);
            await db.SaveChangesAsync();
            aliceTodoId = todo.Id;
        }
        _factory.SignInAs(null);

        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/internal/score-nudges")
        {
            Content = JsonContent.Create(new
            {
                scores = new[] { new { todoId = aliceTodoId, reason = "nudge" } },
            }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Bearer);
        request.Headers.Add(AgentServiceAuthenticationHandler.ActingUserHeader, bob.Id.ToString());

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task ScoreNudges_For_Own_Todo_Persists_Reason_And_Returns_200()
    {
        var (alice, _, _, _) = await SeedAsync();

        Guid aliceTodoId;
        using (var scope = _factory.Services.CreateScope())
        {
            _factory.SignInAs(alice.Id);
            var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
            var todo = TodoItem.Create(alice.Id, "stretch");
            db.TodoItems.Add(todo);
            await db.SaveChangesAsync();
            aliceTodoId = todo.Id;
        }
        _factory.SignInAs(null);

        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/internal/score-nudges")
        {
            Content = JsonContent.Create(new
            {
                scores = new[] { new { todoId = aliceTodoId, reason = "5pm reminder" } },
            }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Bearer);
        request.Headers.Add(AgentServiceAuthenticationHandler.ActingUserHeader, alice.Id.ToString());

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        using var verifyScope = _factory.Services.CreateScope();
        _factory.SignInAs(alice.Id);
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<VioletDbContext>();
        var updated = await verifyDb.TodoItems
            .IgnoreQueryFilters()
            .SingleAsync(t => t.Id == aliceTodoId);
        updated.LastNudgeReason.Should().Be("5pm reminder");
    }

    [Fact]
    public async Task WeeklyReview_Creates_Conversation_Of_Type_WeeklyReview()
    {
        var (alice, _, _, _) = await SeedAsync();
        _factory.SignInAs(null);

        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/internal/weekly-review")
        {
            Content = JsonContent.Create(new { summary = "Week 16 review" }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Bearer);
        request.Headers.Add(AgentServiceAuthenticationHandler.ActingUserHeader, alice.Id.ToString());

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var doc = await response.Content.ReadFromJsonAsync<JsonElement>();
        var conversationId = doc.GetProperty("conversationId").GetGuid();

        using var verifyScope = _factory.Services.CreateScope();
        _factory.SignInAs(alice.Id);
        var db = verifyScope.ServiceProvider.GetRequiredService<VioletDbContext>();
        var convo = await db.Conversations
            .IgnoreQueryFilters()
            .SingleAsync(c => c.Id == conversationId);
        convo.Type.Should().Be(ConversationType.WeeklyReview);
        convo.OwnerId.Should().Be(alice.Id);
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
}
