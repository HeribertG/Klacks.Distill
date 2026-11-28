// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Interfaces;

public interface IProviderConnectivityProbe
{
    /// <summary>
    /// Asks the "models" endpoint below a catalog endpoint, without any key, whether a provider answers there.
    /// </summary>
    /// <param name="baseUrl">Catalog endpoint with a trailing slash</param>
    Task<ProviderConnectivity> ProbeAsync(string baseUrl, CancellationToken cancellationToken);
}
