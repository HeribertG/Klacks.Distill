// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

namespace Klacks.Distill.Api.Application.Assistant;

/// <summary>
/// Builds the masking dictionary from the dictionary source: sender names are names, sender addresses, account user names and hosts are
/// handles and hosts, the display names of the accounts are names (a display name that is an address is a handle), and the display
/// names and keys of the verified known services stay readable (owner decision Q10: they are not personal data). Only the senders
/// are capped; the accounts are always complete. Every call reads the current data, so a sender that arrived a minute ago is masked.
/// </summary>
/// <param name="source">Reads the values every reference and account holds</param>
public sealed class PseudonymDictionarySource(IAssistantDictionarySource source) : IPseudonymDictionarySource
{
    public async Task<PseudonymDictionary> BuildAsync(CancellationToken cancellationToken)
    {
        var values = await source.ListDictionaryValuesAsync(AssistantDefaults.MaxDictionaryNames, cancellationToken);
        var readable = KnownServices.All.SelectMany(service => new[] { service.DisplayName, service.Key });
        var addressValues = values.SenderAddresses.Concat(values.AccountUserNames).Concat(values.AccountDisplayNames).Concat(values.AccountHosts);
        return PseudonymDictionary.Build(values.SenderNames, addressValues, readable);
    }
}
