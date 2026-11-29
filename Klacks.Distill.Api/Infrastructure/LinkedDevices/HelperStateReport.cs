// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// A <c>state</c> line: the state, the end of a temporary ban, and the own account once linked.
/// </summary>
public sealed record HelperStateReport(HelperNetworkState State, DateTime? UntilUtc, LinkedDeviceSelf? Self);
