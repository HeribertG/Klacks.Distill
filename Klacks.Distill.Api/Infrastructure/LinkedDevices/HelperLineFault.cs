// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// Why a helper line was refused: a fixed code (<c>HelperFaultCodes</c>) and the JSON field name. It never holds a value of the line,
/// so it can be logged as it is.
/// </summary>
public sealed record HelperLineFault(string Code, string Field);
