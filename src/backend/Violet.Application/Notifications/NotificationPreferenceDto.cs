using Violet.Domain.Enums;

namespace Violet.Application.Notifications;

/// <summary>Wire shape for the notification preference aggregate. Plan-007 T30.</summary>
public sealed record NotificationPreferenceDto(
    Guid Id,
    IReadOnlyList<ChannelBindingDto> Channels);

public sealed record ChannelBindingDto(
    Channel Channel,
    bool IsEnabled,
    string Address,
    TimeOnly? QuietHoursStartLocal,
    TimeOnly? QuietHoursEndLocal,
    int DailyCap);
