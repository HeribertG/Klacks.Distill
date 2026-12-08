// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// The body kind (<c>{ "kind": … }</c>) of every answer of the open-link route except 200 and 404: Distill's own kind, never
/// Microsoft's text. Sent as its name; append new values at the end, never renumber.
/// </summary>
public enum MailOpenLinkRefusal
{
    MessageGone = 0,
    Ambiguous = 1,
    OpenLinksNotSetUp = 2,
    OpenLinksNeedRenewal = 3,
    MailboxNeedsSignIn = 4,
    MicrosoftNotConfigured = 5,
    NoOpenLink = 6,
    NotMailNote = 7,
    GraphThrottled = 8,
    MicrosoftUnavailable = 9,
    MicrosoftAnswerRefused = 10,
    MicrosoftAppRejected = 11,
}
