// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using DnsClient;
using DnsClient.Protocol;
using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Api.Infrastructure.MailExchangers;

/// <summary>
/// Reads the MX records of a domain with DnsClient.NET (Apache-2.0) through the name servers of the system, with a short timeout,
/// one retry and an overall deadline (<see cref="MailExchangerLookupDefaults.Deadline"/>, so several slow name servers cannot hold the
/// request; running out of time is an empty list like any failure). The records are sorted by preference and cut to <see cref="MailExchangerLookupDefaults.MaxExchangers"/>. Any failure is
/// an empty list; the log line names only the exception type, never the domain.
/// </summary>
public sealed class DnsMailExchangerLookup : IMailExchangerLookup
{
    private readonly ILookupClient _client;
    private readonly ILogger<DnsMailExchangerLookup> _logger;

    /// <param name="logger">Logs a failed lookup by exception type</param>
    public DnsMailExchangerLookup(ILogger<DnsMailExchangerLookup> logger)
        : this(
            new LookupClient(new LookupClientOptions
            {
                Timeout = MailExchangerLookupDefaults.Timeout,
                Retries = MailExchangerLookupDefaults.Retries,
                UseCache = true,
                MaximumCacheTimeout = MailExchangerLookupDefaults.MaximumCacheTime,
                ThrowDnsErrors = false,
            }),
            logger)
    {
    }

    internal DnsMailExchangerLookup(ILookupClient client, ILogger<DnsMailExchangerLookup> logger)
    {
        _client = client;
        _logger = logger;
    }

    public async Task<IReadOnlyList<string>> LookupAsync(string domain, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(MailExchangerLookupDefaults.Deadline);
        try
        {
            var answer = await _client.QueryAsync(domain, QueryType.MX, QueryClass.IN, deadline.Token);
            return answer.HasError
                ? []
                : answer.Answers.OfType<MxRecord>()
                    .OrderBy(record => record.Preference)
                    .Take(MailExchangerLookupDefaults.MaxExchangers)
                    .Select(record => record.Exchange.Value)
                    .ToList();
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogInformation("Mail exchanger lookup failed: {ErrorType}", exception.GetType().Name);
            return [];
        }
    }
}
