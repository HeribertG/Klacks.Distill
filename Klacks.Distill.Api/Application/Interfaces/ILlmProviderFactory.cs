// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

public interface ILlmProviderFactory
{
    /// <summary>
    /// Builds the provider of the default model, or returns null when no usable default model is configured.
    /// </summary>
    Task<ConfiguredLlm?> ResolveDefaultAsync(CancellationToken cancellationToken);
}
