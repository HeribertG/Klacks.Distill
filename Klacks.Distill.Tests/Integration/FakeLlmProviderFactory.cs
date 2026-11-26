// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using NSubstitute;

namespace Klacks.Distill.Tests.Integration;

internal sealed class FakeLlmProviderFactory : ILlmProviderFactory
{
    internal const string ApiModelId = "fake-model";

    internal bool Configured { get; set; } = true;

    internal ILLMProvider? Provider { get; set; }

    internal int ResolveCount { get; private set; }

    public Task<ConfiguredLlm?> ResolveDefaultAsync(CancellationToken cancellationToken)
    {
        ResolveCount++;
        return Task.FromResult(Configured ? new ConfiguredLlm(Provider ?? Substitute.For<ILLMProvider>(), ApiModelId) : null);
    }
}
