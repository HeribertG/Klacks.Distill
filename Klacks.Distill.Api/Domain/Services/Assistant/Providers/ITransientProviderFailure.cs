// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Services.Assistant.Providers;

/// <summary>
/// Implemented by a provider exception that stands for a failure worth retrying (rate limit, overload, gateway error), so the
/// domain can decide on a retry without reading the provider's message text.
/// </summary>
public interface ITransientProviderFailure
{
    bool IsTransient { get; }
}
