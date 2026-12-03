// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A pipeline starter whose pass is always already running, so a fetch never starts.
/// </summary>
internal sealed class BusyPipelineStarter : IPipelineBackgroundStarter
{
    public bool TryStart() => false;
}
