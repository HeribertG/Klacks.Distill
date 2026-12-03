// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Assistant.Skills;

/// <summary>
/// Lists Distill's own open notifications to the owner by kind and count, with the state of the Telegram channel, whether the quiet
/// hours run and when the next message may go. Read-only: it sends the overview query and reads nothing else of the notification
/// slice, so it can neither send nor change anything.
/// </summary>
/// <param name="overview">The handler of the owner notification overview query</param>
public sealed class ListOwnerNotificationsSkill(IRequestHandler<ListOpenOwnerNotificationsQuery, OwnerNotificationOverview> overview)
    : IAssistantSkill
{
    private const string Text =
        "List Distill's own open notifications to the owner (deadlines today or tomorrow, sign-ins lost, budget used up, fetching failing for hours): kinds and counts, whether the Telegram channel works, and when the next message may go. It cannot send or change anything.";

    private static readonly string Quiet = string.Format(
        CultureInfo.InvariantCulture, OwnerNotificationRules.QuietHoursFormat, OwnerNotificationRules.QuietStartHour, OwnerNotificationRules.QuietEndHour);

    public string Name => AssistantSkillNames.ListOwnerNotifications;

    public string Description => Text;

    public IReadOnlyList<SkillParameter> Parameters => [];

    public bool IsReadOnly => true;

    public McpExposure McpExposure => McpExposure.Hidden;

    public async Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken)
    {
        var current = await overview.Handle(new ListOpenOwnerNotificationsQuery(), cancellationToken);
        var groups = current.Groups
            .Select(group => new AssistantOwnerNotificationGroup(group.Kind, group.Count, group.FirstDueUtc, group.Reported))
            .ToList();
        return SkillResult.Ok(new AssistantOwnerNotificationsResult(
            groups, current.TelegramConfigured, current.ChannelState, current.QuietNow, current.NextAllowedUtc,
            OwnerNotificationRules.FetchFailureHours, Quiet));
    }
}
