// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Constants;

/// <summary>
/// The response header of a Telegram sign-in step (code, resend, password) that knows the sign-in: <see cref="Waiting"/> when the same
/// sign-in id can be used again, <see cref="Ended"/> when the sign-in no longer exists on the server after this answer.
/// </summary>
public static class SignInStateHeaders
{
    public const string HeaderName = "X-Distill-Sign-In";
    public const string Waiting = "waiting";
    public const string Ended = "ended";
}
