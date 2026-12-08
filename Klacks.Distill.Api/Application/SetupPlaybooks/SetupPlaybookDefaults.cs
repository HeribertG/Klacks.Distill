// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// The limits of a setup playbook run: how many of the last error codes it keeps, after how many identical errors in one step it
/// counts as a loop, after how many failures the general mail playbook counts as not getting further, and after how many minutes
/// without a start, a signal or a pick a run counts as abandoned (long enough for a slow sign-in on a provider's page).
/// </summary>
public static class SetupPlaybookDefaults
{
    public const int RecentErrorLimit = 5;
    public const int LoopLimit = 4;
    public const int UnknownProviderFailureLimit = 2;
    public const int RunIdleMinutes = 120;
}
