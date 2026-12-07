// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Assistant.Skills;

/// <summary>
/// Tells where the channel setup guide stands: its state, every kind Distill can read with whether it can be connected here (and
/// why not), whether an account of it exists, whether the owner chose, skipped or finished it, the open kinds in walking order and
/// the services that come by mail. Read-only through the overview query; never an account name, host or secret. Hidden from MCP: the
/// guide is a part of Distill's own pages.
/// </summary>
/// <param name="overview">The handler of the overview query</param>
public sealed class GetChannelSetupSkill(IRequestHandler<GetChannelSetupQuery, ChannelSetupOverview> overview) : IAssistantSkill
{
    private const string Text =
        "Get where the channel setup guide stands: which kinds of channels Distill can read here and why one is not available, which kinds already have an account, which the owner chose, skipped or still has open, and which services come in through a mailbox. It never names an account, a host or a credential.";

    public string Name => AssistantSkillNames.GetChannelSetup;

    public string Description => Text;

    public IReadOnlyList<SkillParameter> Parameters => [];

    public bool IsReadOnly => true;

    public McpExposure McpExposure => McpExposure.Hidden;

    public async Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken)
    {
        var current = await overview.Handle(new GetChannelSetupQuery(), cancellationToken);
        var kinds = current.Channels
            .Select(channel => new AssistantChannelItem(
                channel.Kind, channel.Available, channel.Reason, channel.Accounts > 0, channel.Chosen, channel.Skipped, channel.Done))
            .ToList();
        return SkillResult.Ok(
            new AssistantChannelSetupResult(current.State, current.AiReady, kinds, current.Open, current.MailRouteServices),
            isDistillAuthored: true);
    }
}
