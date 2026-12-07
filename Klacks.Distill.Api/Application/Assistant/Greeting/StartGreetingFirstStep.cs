// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Assistant.Greeting;

/// <summary>
/// The first setup step a fresh installation still lacks, which turns a full greeting with nothing to report into a welcome:
/// <see cref="ConnectAi"/> while no default model was ever chosen, else <see cref="ConnectSource"/> while no source is connected;
/// <see cref="None"/> once both exist.
/// </summary>
public enum StartGreetingFirstStep
{
    None,
    ConnectAi,
    ConnectSource,
}
