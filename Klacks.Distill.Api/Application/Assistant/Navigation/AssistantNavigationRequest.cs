// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Navigation;

/// <summary>
/// One navigation a skill asked for in the running turn: a fixed target and, for the add dialog only, its kind. Never a free address.
/// </summary>
/// <param name="Target">Where the owner's screen goes</param>
/// <param name="Kind">The kind of the add dialog; null for the channel setup guide</param>
public sealed record AssistantNavigationRequest(AssistantNavigationTarget Target, SourceKind? Kind)
{
    public static AssistantNavigationRequest ChannelSetup { get; } = new(AssistantNavigationTarget.ChannelSetup, null);

    public static AssistantNavigationRequest AddAccount(SourceKind kind) => new(AssistantNavigationTarget.AddAccount, kind);
}
