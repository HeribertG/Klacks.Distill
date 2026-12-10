// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Answers the mail exchanger lookup from a table set by the test, so no test asks a real DNS server; an unknown domain has no records.
/// </summary>
internal sealed class FakeMailExchangerLookup : IMailExchangerLookup
{
    internal Dictionary<string, IReadOnlyList<string>> Records { get; } = new(StringComparer.Ordinal);

    internal List<string> AskedDomains { get; } = [];

    public Task<IReadOnlyList<string>> LookupAsync(string domain, CancellationToken cancellationToken)
    {
        AskedDomains.Add(domain);
        return Task.FromResult(Records.TryGetValue(domain, out var records) ? records : (IReadOnlyList<string>)[]);
    }
}
