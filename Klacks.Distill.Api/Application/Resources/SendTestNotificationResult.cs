// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// What the owner's request for a test message came to: it was sent (with how the delivery ended), the channel was not ready, or
/// the cooldown of the test message still runs (with the seconds to wait).
/// </summary>
/// <param name="State">Sent, not ready or cooling down</param>
/// <param name="Outcome">How the delivery ended; only when the state is <c>Sent</c></param>
/// <param name="RetryAfterSeconds">Seconds until the next test message may go; only when the state is <c>Cooldown</c></param>
public sealed record SendTestNotificationResult(SendTestNotificationState State, OwnerNotificationDeliveryOutcome? Outcome, int? RetryAfterSeconds);
