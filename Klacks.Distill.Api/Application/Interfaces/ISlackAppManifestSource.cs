// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The Slack app manifest the user pastes into Slack to create his own read-only app.
/// </summary>
public interface ISlackAppManifestSource
{
    string Read();
}
