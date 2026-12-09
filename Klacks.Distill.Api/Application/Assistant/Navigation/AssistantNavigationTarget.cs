// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Assistant.Navigation;

/// <summary>
/// The fixed places a navigation skill may open on the owner's screen: the add dialog of one kind, or the channel setup guide.
/// </summary>
public enum AssistantNavigationTarget
{
    AddAccount,
    ChannelSetup,
}
