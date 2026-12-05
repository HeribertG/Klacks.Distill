// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// How the recorded step ended. A lock row is <c>Failed</c>, like the failed attempt that set it. Stored as a small integer: append new
/// values at the end, never renumber.
/// </summary>
public enum SignInEventOutcome : short
{
    Succeeded = 0,
    Failed = 1,
}
