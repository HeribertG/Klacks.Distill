// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Navigation;
using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.ChannelSetup;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Assistant.Skills;

/// <summary>
/// Opens, on the owner's screen, the add dialog of one kind of channel (design 5, 8). Its only parameter is the exact name of a kind of
/// the channel catalogue; it refuses any other value, a kind that cannot be connected here and a second call in the same turn. It
/// changes no data and creates no account: it records the kind for the turn, which sends the event <c>navigate</c>; the owner types
/// his data into the dialog himself. A prompt injection can therefore at most open a dialog. Hidden from MCP.
/// </summary>
/// <param name="overview">The handler of the overview query (availability)</param>
/// <param name="navigation">The navigation of the running turn</param>
public sealed class OpenAddAccountSkill(
    IRequestHandler<GetChannelSetupQuery, ChannelSetupOverview> overview,
    AssistantNavigationTurnState navigation) : IAssistantSkill
{
    private const string Text =
        "Open the dialog \"add account\" for one kind of channel on the owner's screen, so he can connect it himself. It creates nothing and you never see or ask for passwords, codes or tokens.";

    private const string KindText = "The kind of channel whose add dialog opens.";

    private const string OpenedNote =
        "Distill opens the add dialog of this kind on the owner's screen; he enters his data there himself. Never ask him for a password, code or token.";

    public string Name => AssistantSkillNames.OpenAddAccount;

    public string Description => Text;

    public IReadOnlyList<SkillParameter> Parameters { get; } =
    [
        new(AssistantSkillParameterNames.Kind, KindText, SkillParameterType.Enum, true,
            ChannelCatalogue.Entries.Select(entry => entry.Kind.ToString()).ToList()),
    ];

    public bool IsReadOnly => true;

    public McpExposure McpExposure => McpExposure.Hidden;

    public async Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken)
    {
        var raw = SkillParameterReader.Read<string>(parameters, AssistantSkillParameterNames.Kind);
        if (!SourceKindNames.TryParseExact(raw, out var kind) || ChannelCatalogue.Find(kind) is null)
        {
            return SkillResult.Failure(AssistantSkillErrors.InvalidParameter);
        }

        var current = await overview.Handle(new GetChannelSetupQuery(), cancellationToken);
        if (current.Channels.FirstOrDefault(channel => channel.Kind == kind) is not { Available: true })
        {
            return SkillResult.Failure(AssistantSkillErrors.ChannelUnavailable);
        }

        return navigation.TryRequestAddAccount(kind)
            ? SkillResult.Ok(new AssistantNavigationResult(kind, OpenedNote), isDistillAuthored: true)
            : SkillResult.Failure(AssistantSkillErrors.OneNavigationPerTurn);
    }
}
