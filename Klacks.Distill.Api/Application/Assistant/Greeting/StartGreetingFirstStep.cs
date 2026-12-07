// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Assistant.Greeting;

/// <summary>
/// The first setup step a fresh installation still lacks, which turns a full greeting with nothing to report into a welcome:
/// <see cref="ConnectAi"/> while no default model was ever chosen, else <see cref="ConnectSource"/> while no source is connected;
/// <see cref="None"/> once both exist. <see cref="ContinueChannelSetup"/> while the owner postponed or still runs the channel setup
/// guide and a chosen kind is neither connected nor skipped (a reminder, not a welcome: it may come with facts and the model may still
/// word the greeting).
/// </summary>
public enum StartGreetingFirstStep
{
    None,
    ConnectAi,
    ConnectSource,
    ContinueChannelSetup,
}
