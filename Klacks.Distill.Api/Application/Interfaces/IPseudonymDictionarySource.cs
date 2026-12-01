// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Builds the masking dictionary of one turn from the current data: sender names, handles, hosts and account user names, without the
/// names of verified known services. A failure is not swallowed: a turn without a dictionary must not reach a model.
/// </summary>
public interface IPseudonymDictionarySource
{
    Task<PseudonymDictionary> BuildAsync(CancellationToken cancellationToken);
}
