// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The keys of the waiting authenticator set-ups: <see cref="Setup"/> for the one set-up of the first setup in the internet mode, and
/// the session id (32 hex digits) for the set-up of a signed-in owner, so the two never meet and a set-up belongs to one session only.
/// </summary>
public static class PendingTotpEnrolmentKeys
{
    public const string Setup = "setup";

    /// <param name="sessionId">The session a set-up is bound to</param>
    public static string ForSession(Guid sessionId) => sessionId.ToString("N", CultureInfo.InvariantCulture);
}