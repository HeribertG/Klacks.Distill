// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// After a crash: give up (the crash limit is reached) or start again after <see cref="Delay"/>.
/// </summary>
public sealed record HelperRestartDecision(bool GiveUp, TimeSpan Delay);
