// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Reads the mail exchanger (MX) records of a domain through the system's DNS resolvers. Only the domain is asked for, never an
/// address. A failure, a timeout or a domain without records is an empty list, never an exception; only a cancellation by the caller
/// propagates.
/// </summary>
public interface IMailExchangerLookup
{
    /// <param name="domain">A validated domain, lower case ASCII</param>
    /// <param name="cancellationToken">Cancels the lookup</param>
    /// <returns>The exchanger host names, most preferred first, at most a few</returns>
    Task<IReadOnlyList<string>> LookupAsync(string domain, CancellationToken cancellationToken);
}
