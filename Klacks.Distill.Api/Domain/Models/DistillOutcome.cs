// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// Result of distilling one message. There are three results: a note; no valid note although the model answered
/// (<see cref="Note"/> is null and <see cref="ProviderUnavailable"/> is false: counts as a failed attempt); or the
/// provider could not be used at all (<see cref="ProviderUnavailable"/> is true: the message is not at fault and no
/// attempt is used).
/// </summary>
/// <param name="Note">The distilled note, or null</param>
/// <param name="InputTokens">Input tokens the provider reported over all calls for this message</param>
/// <param name="OutputTokens">Output tokens the provider reported over all calls for this message</param>
/// <param name="ProviderUnavailable">True when the provider reported a failure or could not be reached</param>
public sealed record DistillOutcome(DistilledNote? Note, int InputTokens, int OutputTokens, bool ProviderUnavailable = false);
