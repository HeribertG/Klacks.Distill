// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The answer to a model list request.
/// </summary>
/// <param name="Outcome">Whether the list was read, and why not</param>
/// <param name="Models">The listed models; empty unless <see cref="ModelListOutcome.Listed"/></param>
/// <param name="Incomplete">True when the provider signalled that more pages follow, so the list does not hold every model</param>
public sealed record ProviderModelList(ModelListOutcome Outcome, IReadOnlyList<DiscoveredModel> Models, bool Incomplete = false);
