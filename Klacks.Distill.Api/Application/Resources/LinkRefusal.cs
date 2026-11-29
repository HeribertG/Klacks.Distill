// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The body of a refused link start: a fixed kind and, for an unavailable helper, the reason. Never anything from the request.
/// </summary>
/// <param name="Kind">HelperMissing, HelperRejected, LinkPending, NotLinkedDeviceAccount or StillLinked</param>
/// <param name="Reason">For an unavailable helper: the name of its <c>HelperUnavailableReason</c></param>
public sealed record LinkRefusal(
    string Kind,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Reason = null);
