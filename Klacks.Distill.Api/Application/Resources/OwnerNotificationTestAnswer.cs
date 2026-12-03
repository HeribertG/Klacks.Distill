// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The body of the answer to a sent test message: how the delivery ended.
/// </summary>
/// <param name="Outcome">How the delivery ended</param>
public sealed record OwnerNotificationTestAnswer(OwnerNotificationDeliveryOutcome Outcome);
