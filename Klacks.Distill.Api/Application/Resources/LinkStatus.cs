// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json.Serialization;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The answer of <c>GET /api/linked-device-links/{linkId}</c>. <see cref="LinkData"/> (JSON <c>data</c>) is the QR string or the
/// pairing code, set only in the phase Step: a secret while it is valid (design D9), never logged; the string form never shows it.
/// </summary>
/// <param name="Phase">Waiting, Step, Done or Failed</param>
/// <param name="Display">In the phase Step: whether <see cref="LinkData"/> is a QR string or a pairing code</param>
/// <param name="LinkData">In the phase Step: the QR string or the pairing code</param>
/// <param name="ExpiresUtc">In the phase Step the end of this step, otherwise the end of the link</param>
/// <param name="AccountId">In the phase Done: the linked account</param>
/// <param name="Renewed">In the phase Done: true for a re-link</param>
/// <param name="Reason">In the phase Failed: why</param>
public sealed record LinkStatus(
    LinkPhase Phase,
    LinkMethod? Display,
    [property: JsonPropertyName("data")] string? LinkData,
    DateTime ExpiresUtc,
    Guid? AccountId,
    bool? Renewed,
    LinkFailureReason? Reason)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(Phase)).Append(" = ").Append(Phase).Append(", ").Append(nameof(Reason)).Append(" = ").Append(Reason);
        return true;
    }
}
