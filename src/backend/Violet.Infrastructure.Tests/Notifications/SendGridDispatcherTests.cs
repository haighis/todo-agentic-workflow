using System.Net;
using System.Net.Http.Headers;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SendGrid;
using SendGrid.Helpers.Mail;
using Violet.Application.Notifications;
using Violet.Domain.Enums;
using Violet.Infrastructure.Notifications;
using Xunit;

namespace Violet.Infrastructure.Tests.Notifications;

/// <summary>
/// Plan-002 T13 — verifies the SendGrid dispatcher classifies the SDK's
/// response status correctly. Uses a fake <see cref="ISendGridClient"/>
/// implementation rather than WireMock because the SendGrid SDK uses an
/// HttpClient it constructs internally and is not redirectable.
/// </summary>
public class SendGridDispatcherTests
{
    private static SendGridDispatcher Build(FakeSendGridClient client, SendGridOptions? options = null)
    {
        var monitor = new TestOptionsMonitor<SendGridOptions>(options ?? new SendGridOptions
        {
            ApiKey = "key", FromEmail = "noreply@violet.app", FromName = "Violet",
        });
        return new SendGridDispatcher(client, monitor, NullLogger<SendGridDispatcher>.Instance);
    }

    private static OutboundMessage Msg() => new(
        UserId: Guid.NewGuid(),
        Address: "alice@example.com",
        Subject: "Hello",
        Body: "plain body",
        TemplateId: "test_delivery",
        TemplateData: new Dictionary<string, string> { ["taskTitle"] = "ship" },
        IdempotencyKey: "abc123");

    [Fact]
    public async Task Success_2xx_Returns_Ok_With_ProviderMessageId()
    {
        var client = new FakeSendGridClient(HttpStatusCode.Accepted, headers: new Dictionary<string, string>
        {
            ["X-Message-Id"] = "send-grid-123",
        });
        var dispatcher = Build(client);
        var result = await dispatcher.SendAsync(Msg(), default);
        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("send-grid-123");
    }

    [Fact]
    public async Task TooManyRequests_Maps_To_Transient_With_RetryAfter()
    {
        var client = new FakeSendGridClient(HttpStatusCode.TooManyRequests, headers: new Dictionary<string, string>
        {
            ["Retry-After"] = "12",
        });
        var dispatcher = Build(client);
        var result = await dispatcher.SendAsync(Msg(), default);
        result.IsTransient.Should().BeTrue();
        result.RetryAfterSeconds.Should().Be(12);
    }

    [Fact]
    public async Task ServerError_Maps_To_Transient()
    {
        var client = new FakeSendGridClient(HttpStatusCode.InternalServerError);
        var dispatcher = Build(client);
        var result = await dispatcher.SendAsync(Msg(), default);
        result.IsTransient.Should().BeTrue();
    }

    [Fact]
    public async Task BadRequest_Maps_To_Permanent()
    {
        var client = new FakeSendGridClient(HttpStatusCode.BadRequest);
        var dispatcher = Build(client);
        var result = await dispatcher.SendAsync(Msg(), default);
        result.Success.Should().BeFalse();
        result.IsTransient.Should().BeFalse();
    }

    [Fact]
    public async Task Sends_Template_Id_When_Mapped()
    {
        var client = new FakeSendGridClient(HttpStatusCode.Accepted);
        var options = new SendGridOptions
        {
            ApiKey = "key", FromEmail = "noreply@violet.app", FromName = "Violet",
            TemplateIds = { ["test_delivery"] = "d-template-id-99" },
        };
        var dispatcher = Build(client, options);
        await dispatcher.SendAsync(Msg(), default);
        client.LastSerialized.Should().Contain("d-template-id-99");
    }

    [Fact]
    public void Channel_Property_Is_Email()
    {
        var dispatcher = Build(new FakeSendGridClient(HttpStatusCode.OK));
        dispatcher.Channel.Should().Be(Channel.Email);
    }

    private sealed class FakeSendGridClient : ISendGridClient
    {
        private readonly HttpStatusCode _status;
        private readonly Dictionary<string, string> _headers;
        public string? LastSerialized { get; private set; }

        public FakeSendGridClient(HttpStatusCode status, Dictionary<string, string>? headers = null)
        {
            _status = status;
            _headers = headers ?? new Dictionary<string, string>();
        }

        public string UrlPath { get; set; } = string.Empty;
        public string Version { get; set; } = string.Empty;
        public string MediaType { get; set; } = string.Empty;

        public Task<Response> SendEmailAsync(SendGridMessage msg, CancellationToken cancellationToken = default)
        {
            LastSerialized = msg.Serialize();
            return BuildResponse();
        }

        public Task<Response> RequestAsync(SendGridClient.Method method, string requestBody = null!,
            string queryParams = null!, string urlPath = null!, CancellationToken cancellationToken = default)
            => BuildResponse();

        public Task<Response> MakeRequest(HttpRequestMessage request, CancellationToken cancellationToken = default)
            => BuildResponse();

        public AuthenticationHeaderValue AddAuthorization(KeyValuePair<string, string> header)
            => new("Bearer", header.Value);

        private Task<Response> BuildResponse()
        {
            var msg = new HttpResponseMessage(_status);
            foreach (var kv in _headers)
            {
                msg.Headers.TryAddWithoutValidation(kv.Key, kv.Value);
            }
            return Task.FromResult(new Response(_status, msg.Content, msg.Headers));
        }
    }

    private sealed class TestOptionsMonitor<T> : IOptionsMonitor<T> where T : class
    {
        public TestOptionsMonitor(T value) { CurrentValue = value; }
        public T CurrentValue { get; }
        public T Get(string? name) => CurrentValue;
        public IDisposable OnChange(Action<T, string?> listener) => new Noop();
        private sealed class Noop : IDisposable { public void Dispose() { } }
    }
}
