using System.Security.Cryptography;
using System.Text;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Violet.Application.Abstractions;
using Violet.Domain.Abstractions;
using Violet.Domain.Common;
using Violet.Domain.Enums;
using Violet.Domain.Notifications;

namespace Violet.Application.Notifications;

/// <summary>
/// Kicks off channel-address verification. Plan-002 T27.
/// </summary>
/// <remarks>
/// For SMS the handler dispatches the generated 6-digit code via the usual
/// notification pipeline under the <c>verification_code</c> template id. A
/// <see cref="VerificationCode"/> row is persisted carrying only the
/// SHA-256 hash of the plaintext — the plaintext itself never touches the
/// database so a leaked table dump cannot be replayed.
/// </remarks>
public sealed record StartChannelVerificationCommand(Channel Channel, string Address) : IRequest;

public sealed class StartChannelVerificationValidator : AbstractValidator<StartChannelVerificationCommand>
{
    public StartChannelVerificationValidator()
    {
        RuleFor(x => x.Channel).IsInEnum();
        RuleFor(x => x.Address).NotEmpty().MaximumLength(FieldMaxLengths.VerificationCodeAddress);
    }
}

public sealed class StartChannelVerificationHandler : IRequestHandler<StartChannelVerificationCommand>
{
    /// <summary>Lifetime of the issued code. Short window matches the ADR rule.</summary>
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(10);

    private readonly IVioletDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;
    private readonly INotificationChannelRegistry _registry;
    private readonly INotificationTemplateRenderer _renderer;
    private readonly ILogger<StartChannelVerificationHandler> _logger;

    public StartChannelVerificationHandler(
        IVioletDbContext db,
        ICurrentUser currentUser,
        IClock clock,
        INotificationChannelRegistry registry,
        INotificationTemplateRenderer renderer,
        ILogger<StartChannelVerificationHandler> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _renderer = renderer ?? throw new ArgumentNullException(nameof(renderer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task Handle(StartChannelVerificationCommand request, CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        var plaintext = GenerateCode();
        var hash = HashCode(plaintext);
        var code = VerificationCode.Issue(
            ownerId: _currentUser.Id,
            channel: request.Channel,
            address: request.Address,
            codeHash: hash,
            expiresUtc: now.Add(CodeLifetime));
        _db.VerificationCodes.Add(code);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (request.Channel == Channel.Sms)
        {
            // Dispatch the code inline via the Twilio dispatcher. The built-in
            // renderer exposes a `verification_code` template carrying the
            // user's code in the `code` placeholder.
            var rendered = _renderer.Render("verification_code",
                new Dictionary<string, string> { ["code"] = plaintext });
            var message = new OutboundMessage(
                UserId: _currentUser.Id,
                Address: request.Address,
                Subject: rendered.Subject,
                Body: rendered.Body,
                TemplateId: "verification_code",
                TemplateData: new Dictionary<string, string> { ["code"] = plaintext });
            var dispatcher = _registry.Resolve(request.Channel);
            var result = await dispatcher.SendAsync(message, cancellationToken).ConfigureAwait(false);
            if (!result.Success)
            {
                _logger.LogWarning(
                    "Verification-code dispatch failed for user {UserId} channel {Channel}: {Code} {Message}.",
                    _currentUser.Id, request.Channel, result.ErrorCode, result.ErrorMessage);
            }
        }
        else
        {
            _logger.LogInformation(
                "Verification code issued for user {UserId} channel {Channel} (no out-of-band delivery implemented).",
                _currentUser.Id, request.Channel);
        }
    }

    /// <summary>Generates a 6-digit numeric code (zero-padded). Cryptographic RNG source.</summary>
    internal static string GenerateCode()
    {
        Span<byte> buffer = stackalloc byte[4];
        RandomNumberGenerator.Fill(buffer);
        var value = BitConverter.ToUInt32(buffer) % 1_000_000u;
        return value.ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
    }

    internal static string HashCode(string plaintext)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(plaintext));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
