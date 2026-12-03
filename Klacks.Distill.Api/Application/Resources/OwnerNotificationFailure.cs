// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The body of a refusal that is no field error: a short fixed word that names the reason. Nothing of the bot service's own answer is
/// part of it.
/// </summary>
/// <param name="Reason">The fixed word, sent as <c>code</c></param>
public sealed record OwnerNotificationFailure([property: JsonPropertyName("code")] string Reason)
{
    public override string ToString() => nameof(OwnerNotificationFailure);
}
