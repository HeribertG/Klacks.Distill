// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The ids of the two models of the local speech service (Klacks.Stt) as the service names them: <see cref="Recognition"/> turns
/// speech into text (Parakeet, CC-BY-4.0 by NVIDIA), <see cref="Voice"/> reads text aloud (Supertonic, BigScience OpenRAIL-M by
/// Supertone). <see cref="All"/> is the order in which Distill installs them.
/// </summary>
public static class SpeechModelIds
{
    public const string Recognition = "parakeet-tdt-0.6b-v3-int8";
    public const string Voice = "supertonic-3-int8";

    public static IReadOnlyList<string> All { get; } = [Recognition, Voice];
}
