// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Constants;

/// <summary>
/// The flood brake of the routes that check a password or a code (login design §7.2, "not a lock"): in the internet mode at most
/// <see cref="PermitsPerWindow"/> requests per client address (IPv6 by its /64 network) in <see cref="WindowSeconds"/> seconds, without a
/// queue. It refuses before the controller, so a flood never reaches the persistent brake or the CPU of the password hash (the
/// authentication middleware in front of it still reads the session cookie); it
/// counts every request, right or wrong, and forgets everything on a restart. The local mode has no flood brake.
/// </summary>
public static class SessionRateLimit
{
    public const string PolicyName = "distill-session-auth";
    public const string PartitionPrefix = "rl:";
    public const string NoLimitPartition = "local";
    public const int PermitsPerWindow = 30;
    public const int WindowSeconds = 60;
}
