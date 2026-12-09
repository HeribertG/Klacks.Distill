// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.SetupPlaybooks;

/// <summary>
/// The fallback a run handed over: why, and at which error.
/// </summary>
/// <param name="Reason">Why the playbook handed over</param>
/// <param name="Error">The error of the failure that raised it, written as its enum type and value</param>
public sealed record SetupFallbackTaken(SetupFallbackReason Reason, string Error);
