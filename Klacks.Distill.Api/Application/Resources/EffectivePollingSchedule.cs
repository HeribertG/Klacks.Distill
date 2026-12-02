// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// When the timer starts automatic passes: the owner's switch and interval, with the operator kill switch on top.
/// </summary>
/// <param name="AutoPollingEnabled">The owner's switch; true until the owner turns it off</param>
/// <param name="PollIntervalMinutes">Minutes between two automatic passes, from the owner's setting or else the configuration</param>
/// <param name="DisabledByServer">The configuration (<c>Distill:PollingEnabled</c> = false) switches the timer off, whatever the owner chose</param>
public sealed record EffectivePollingSchedule(bool AutoPollingEnabled, int PollIntervalMinutes, bool DisabledByServer)
{
    public bool Enabled => AutoPollingEnabled && !DisabledByServer;
}
