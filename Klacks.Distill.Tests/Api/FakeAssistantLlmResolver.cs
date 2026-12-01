// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The assistant's model door for an API test: it gives the model a test set, or none.
/// </summary>
internal sealed class FakeAssistantLlmResolver : IAssistantLlmResolver
{
    internal AssistantLlm? Llm { get; set; }

    public Task<AssistantLlm?> ResolveAsync(CancellationToken cancellationToken) => Task.FromResult(Llm);
}
