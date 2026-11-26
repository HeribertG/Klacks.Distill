// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;

namespace Klacks.Distill.Tests.Integration;

internal sealed class FixedDistillSettingsProvider(EffectiveDistillSettings settings) : IDistillSettingsProvider
{
    public Task<EffectiveDistillSettings> GetAsync(CancellationToken cancellationToken) => Task.FromResult(settings);
}
