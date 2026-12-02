// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The ten voices of the local Supertonic model (five female, five male) as the speech service names them, and the one used until the
/// owner chooses another. A stored voice must be one of <see cref="All"/>; the database enforces the same list.
/// </summary>
public static class SpeechVoiceIds
{
    public const string Default = "supertonic:F1";

    public static IReadOnlyList<string> All { get; } =
    [
        "supertonic:F1", "supertonic:F2", "supertonic:F3", "supertonic:F4", "supertonic:F5",
        "supertonic:M1", "supertonic:M2", "supertonic:M3", "supertonic:M4", "supertonic:M5",
    ];
}
