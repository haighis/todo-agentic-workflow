using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Violet.Domain.Users;
using Violet.Infrastructure.Persistence;
using Violet.Testing;

namespace Violet.Api.Tests.Infrastructure;

/// <summary>
/// Shared helpers for the Plan-007 Phase 4–6 endpoint tests: seed a user,
/// plant a cookie for that user on an <see cref="HttpClient"/>, and drop
/// state between tests via a fresh two-user fixture.
/// </summary>
public static class EndpointTestHelper
{
    public static async Task<User> SeedUserAsync(this VioletWebAppFactory factory, string? emailOverride = null)
    {
        var user = User.Create(
            displayName: "Test User",
            email: emailOverride ?? $"user-{Guid.NewGuid():N}@example.com",
            ianaTimeZone: "UTC");

        factory.SignInAs(null);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    public static async Task<(User Alice, User Bob)> SeedTwoUsersAsync(this VioletWebAppFactory factory)
    {
        var alice = User.Create("Alice", $"alice-{Guid.NewGuid():N}@example.com", "UTC");
        var bob = User.Create("Bob", $"bob-{Guid.NewGuid():N}@example.com", "UTC");

        factory.SignInAs(null);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
        db.Users.AddRange(alice, bob);
        await db.SaveChangesAsync();
        return (alice, bob);
    }

    public static HttpClient CreateClient(this VioletWebAppFactory factory, bool allowAutoRedirect = false)
    {
        return factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = allowAutoRedirect,
            HandleCookies = true,
        });
    }

    public static async Task SignInAsync(this HttpClient client, Guid userId)
    {
        using var response = await client.PostAsync($"/__test__/sign-in-cookie?userId={userId}", content: null);
        if (response.StatusCode != HttpStatusCode.NoContent)
        {
            throw new InvalidOperationException(
                $"/__test__/sign-in-cookie failed with {response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        }
    }

    public static async Task<T> ReadAsAsync<T>(this HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<T>();
        return body ?? throw new InvalidOperationException($"Response body did not deserialize to {typeof(T).Name}.");
    }
}
