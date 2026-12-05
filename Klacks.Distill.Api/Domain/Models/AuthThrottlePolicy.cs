// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The rule of one brake counter: how many failures within which window lock it, and for how long.
/// </summary>
/// <param name="MaxFailures">The failure that reaches this count sets the lock</param>
/// <param name="Window">How long counted failures stay counted, from the first one</param>
/// <param name="Lock">The length of the first lock</param>
/// <param name="MaxLock">The longest lock of an escalating counter</param>
/// <param name="Escalates">True when every failure after a lock locks again at once, twice as long each time, until a success</param>
public sealed record AuthThrottlePolicy(int MaxFailures, TimeSpan Window, TimeSpan Lock, TimeSpan MaxLock, bool Escalates);
