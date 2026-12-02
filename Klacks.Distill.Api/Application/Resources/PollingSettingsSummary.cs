// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The polling schedule for the settings page.
/// </summary>
/// <param name="AutoPollingEnabled">The owner's switch for automatic reading</param>
/// <param name="PollIntervalMinutes">Effective minutes between two automatic passes</param>
/// <param name="DisabledByServer">The server configuration switches automatic reading off, whatever the switch says</param>
public sealed record PollingSettingsSummary(bool AutoPollingEnabled, int PollIntervalMinutes, bool DisabledByServer);
