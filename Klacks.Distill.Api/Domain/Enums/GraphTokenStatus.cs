// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Whether a Graph access token for the open links of a Microsoft mailbox could be produced, and if not, why.
/// <see cref="AppRejected"/>: Microsoft rejected the application id itself; the stored sign-in is untouched and works again once the
/// id is corrected. <see cref="Unavailable"/>: anything else that says nothing about the mailbox (network, outage).
/// </summary>
public enum GraphTokenStatus
{
    Resolved = 0,
    NeedsRenewal = 1,
    SignInRequired = 2,
    NotConfigured = 3,
    Unavailable = 4,
    AppRejected = 5,
}
