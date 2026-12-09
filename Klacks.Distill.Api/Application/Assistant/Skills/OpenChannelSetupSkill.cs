// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Navigation;
using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Skills;

/// <summary>
/// Opens the channel setup guide on the owner's screen: its selection, or the next open kind when the guide still has open kinds. No
/// parameter. It changes no data and stores no state of the guide: it records the navigation for the turn, which sends the event
/// <c>navigate</c>; the owner picks and connects the channels himself. One navigation per turn, shared with open_add_account. Hidden
/// from MCP.
/// </summary>
/// <param name="navigation">The navigation of the running turn</param>
public sealed class OpenChannelSetupSkill(AssistantNavigationTurnState navigation) : IAssistantSkill
{
    private const string Text =
        "Open the channel setup guide on the owner's screen: it lists the kinds of channels Distill can read here and leads him through connecting the ones he picks, or continues with the channels still open. It changes nothing by itself.";

    private const string OpenedNote =
        "Distill opens the channel setup guide on the owner's screen. He picks the channels and enters his data in Distill's own dialogs himself.";

    public string Name => AssistantSkillNames.OpenChannelSetup;

    public string Description => Text;

    public IReadOnlyList<SkillParameter> Parameters => [];

    public bool IsReadOnly => true;

    public McpExposure McpExposure => McpExposure.Hidden;

    public Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken) =>
        Task.FromResult(navigation.TryRequestChannelSetup()
            ? SkillResult.Ok(new AssistantGuideOpenedResult(OpenedNote), isDistillAuthored: true)
            : SkillResult.Failure(AssistantSkillErrors.OneNavigationPerTurn));
}
