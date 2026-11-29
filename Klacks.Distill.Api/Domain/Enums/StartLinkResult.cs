// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// The answer of a link start or re-link start: started, a malformed request, another link pending, no usable helper, an unknown
/// account, an account that is not WhatsApp or Signal, or an account that needs no new link.
/// </summary>
public enum StartLinkResult
{
    Started = 0,
    Invalid = 1,
    LinkPending = 2,
    HelperUnavailable = 3,
    UnknownAccount = 4,
    NotLinkedDeviceAccount = 5,
    StillLinked = 6,
}
