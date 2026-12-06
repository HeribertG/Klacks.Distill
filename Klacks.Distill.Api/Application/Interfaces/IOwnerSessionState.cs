// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The owner session of the current request, as far as the application needs it: whether it is restricted to the recovery way. Fail
/// closed: without a validated session it counts as restricted.
/// </summary>
public interface IOwnerSessionState
{
    bool RecoveryRestricted { get; }
}
