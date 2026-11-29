// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// Starts helper processes. The real launcher binds each child to Distill's lifetime (Windows Job Object); tests use an in-process fake.
/// </summary>
public interface IHelperProcessLauncher
{
    IHelperProcess Start(HelperLaunchRequest request);
}
