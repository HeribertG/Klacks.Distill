// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Constants;

/// <summary>
/// Size limit of a session request body (sign-in, setup, password change): a password of at most 128 characters needs far less, so
/// a bigger body is refused before it is read.
/// </summary>
public static class SessionRequestLimits
{
    public const int MaxBodyBytes = 16 * 1024;
}
