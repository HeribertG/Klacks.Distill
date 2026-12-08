// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// The limits of a setup playbook run: how many of the last error codes it keeps, after how many identical errors in one step it
/// counts as a loop, and after how many failures the general mail playbook counts as not getting further.
/// </summary>
public static class SetupPlaybookDefaults
{
    public const int RecentErrorLimit = 5;
    public const int LoopLimit = 4;
    public const int UnknownProviderFailureLimit = 2;
}
