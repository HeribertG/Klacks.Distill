// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// A masking dictionary source for the pipeline tests that answers one fixed dictionary and counts how often it was asked.
/// </summary>
/// <param name="dictionary">The dictionary every build returns</param>
internal sealed class FixedPseudonymDictionarySource(PseudonymDictionary dictionary) : IPseudonymDictionarySource
{
    private int _builds;

    internal bool Failing { get; set; }

    internal int Builds => Volatile.Read(ref _builds);

    public Task<PseudonymDictionary> BuildAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _builds);
        if (Failing)
        {
            throw new InvalidOperationException("The dictionary source is unavailable.");
        }

        return Task.FromResult(dictionary);
    }
}
