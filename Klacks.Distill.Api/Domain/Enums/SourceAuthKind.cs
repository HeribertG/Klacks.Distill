// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// How Distill logs in to a mailbox: with a stored password, or with an access token obtained from a stored Microsoft refresh token.
/// Stored as a number: append new values at the end, never renumber.
/// </summary>
public enum SourceAuthKind
{
    Password = 0,
    MicrosoftOAuth = 1,
}
