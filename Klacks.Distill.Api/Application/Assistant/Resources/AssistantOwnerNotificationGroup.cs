// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// One kind of open owner notification as the assistant sees it: how many situations of that kind are due, since when the oldest is
/// due and whether the owner was already told about all of them. Counts and times only; no id, key or name.
/// </summary>
/// <param name="Kind">The kind of situation</param>
/// <param name="Count">How many situations of this kind are due and open</param>
/// <param name="FirstDueUtc">The oldest due time among them</param>
/// <param name="Reported">True when a message already named every one of them</param>
public sealed record AssistantOwnerNotificationGroup(OwnerNotificationKind Kind, int Count, DateTime FirstDueUtc, bool Reported);
