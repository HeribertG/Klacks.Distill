// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The body of a refused «Erneut versuchen» of a linked-device helper: a fixed kind, never anything from the request.
/// </summary>
/// <param name="Kind">NotStopped</param>
public sealed record HelperRestartRefusal(string Kind);
