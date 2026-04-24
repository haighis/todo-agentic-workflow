using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Violet.Api.Tests.Infrastructure;
using Violet.Application.Notifications;
using Violet.Domain.Enums;
using Violet.Infrastructure.Persistence;
using Violet.Testing;
using Xunit;

namespace Violet.Api.Tests.Notifications;

/// <summary>Plan-002 T27 / T28 — verify-start + verify-confirm flow.</summary>
public class PhoneVerificationTests : IClassFixture<PhoneVerificationTests.VerifyFactory>
{
    private readonly VerifyFactory _factory;

    public PhoneVerificationTests(VerifyFactory factory)
    {
        _factory = factory;
        _factory.SmsDispatcher.Sends.Clear();
    }

    [Fact]
    public async Task Start_Dispatches_Code_Via_Sms_Channel()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var response = await client.PostAsJsonAsync(
            "/api/v1/notification-preferences/channels/Sms/verify/start",
            new { address = "+15550009999" });
        response.StatusCode.Should().Be(HttpStatusCode.Accepted);

        _factory.SmsDispatcher.Sends.Should().HaveCount(1);
        var outbound = _factory.SmsDispatcher.Sends.Single();
        outbound.Address.Should().Be("+15550009999");
        outbound.TemplateId.Should().Be("verification_code");
        outbound.Body.Should().MatchRegex(@"\d{6}");
    }

    [Fact]
    public async Task Confirm_Happy_Path_Enables_Binding()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var start = await client.PostAsJsonAsync(
            "/api/v1/notification-preferences/channels/Sms/verify/start",
            new { address = "+15550008888" });
        start.StatusCode.Should().Be(HttpStatusCode.Accepted);

        // Extract the plaintext code from the intercepted Sms dispatch.
        var outbound = _factory.SmsDispatcher.Sends.Single();
        var code = System.Text.RegularExpressions.Regex
            .Match(outbound.Body, @"\d{6}").Value;
        code.Should().NotBeNullOrEmpty();

        using var confirm = await client.PostAsJsonAsync(
            "/api/v1/notification-preferences/channels/Sms/verify/confirm",
            new { address = "+15550008888", code });
        confirm.StatusCode.Should().Be(HttpStatusCode.OK);

        _factory.SignInAs(user.Id);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
        var pref = await db.NotificationPreferences
            .Include(p => p.ChannelBindings)
            .SingleAsync();
        var binding = pref.ChannelBindings.Single(b => b.Channel == Channel.Sms);
        binding.IsEnabled.Should().BeTrue();
        binding.Address.Should().Be("+15550008888");
        _factory.SignInAs(null);
    }

    [Fact]
    public async Task Confirm_Exhausts_After_Five_Wrong_Attempts()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var start = await client.PostAsJsonAsync(
            "/api/v1/notification-preferences/channels/Sms/verify/start",
            new { address = "+15550007777" });
        start.StatusCode.Should().Be(HttpStatusCode.Accepted);

        for (var i = 0; i < 5; i++)
        {
            using var wrong = await client.PostAsJsonAsync(
                "/api/v1/notification-preferences/channels/Sms/verify/confirm",
                new { address = "+15550007777", code = "000000" });
            wrong.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        using var sixth = await client.PostAsJsonAsync(
            "/api/v1/notification-preferences/channels/Sms/verify/confirm",
            new { address = "+15550007777", code = "000000" });
        sixth.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    /// <summary>
    /// Factory that swaps the Twilio dispatcher for a <see cref="TestDispatcher"/>
    /// so the Sms verify flow can be run without a wire call — the test
    /// reads the plaintext code back out of the captured <c>OutboundMessage</c>.
    /// </summary>
    public sealed class VerifyFactory : VioletWebAppFactory
    {
        public TestDispatcher SmsDispatcher { get; } = TestDispatcher.WithChannel(Channel.Sms);
        public TestDispatcher EmailDispatcher { get; } = TestDispatcher.WithChannel(Channel.Email);
        public TestDispatcher SlackDispatcher { get; } = TestDispatcher.WithChannel(Channel.Slack);
        public TestDispatcher NoOpDispatcher { get; } = new TestDispatcher();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IChannelDispatcher>();
                services.RemoveAll<INotificationChannelRegistry>();
                services.AddSingleton<IChannelDispatcher>(SmsDispatcher);
                services.AddSingleton<IChannelDispatcher>(EmailDispatcher);
                services.AddSingleton<IChannelDispatcher>(SlackDispatcher);
                services.AddSingleton<IChannelDispatcher>(NoOpDispatcher);
                services.AddSingleton<INotificationChannelRegistry>(sp =>
                    new Violet.Infrastructure.Notifications.NotificationChannelRegistry(
                        sp.GetServices<IChannelDispatcher>()));
            });
        }
    }
}
