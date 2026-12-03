// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Assistant.Greeting;

/// <summary>
/// The tokens a greeting was charged to the daily budget; 0 and 0 when no model call was made. Above 0 also for a rejected or timed-out
/// call, because a call that was made is paid for.
/// </summary>
/// <param name="Input">Input tokens charged</param>
/// <param name="Output">Output tokens charged</param>
public sealed record StartGreetingTokens(int Input, int Output)
{
    public static StartGreetingTokens None { get; } = new(0, 0);
}
