// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// Finds the explanation of an error for a playbook: the playbook's own stumble wins, then the general part
/// (<see cref="SetupExplanationKeys"/>). An error neither of them knows is not explained.
/// </summary>
public static class SetupExplanations
{
    public static SetupPlaybookStumble? StumbleOf(SetupPlaybook playbook, string error) =>
        playbook.Stumbles.FirstOrDefault(stumble => stumble.Error == error);

    public static bool Explains(SetupPlaybook playbook, string error) =>
        StumbleOf(playbook, error) is not null || SetupExplanationKeys.Find(playbook.Kind, error) is not null;
}
