// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.MailExchangers;

/// <summary>
/// Limits of the mail exchanger lookup: a short time per try, one retry, an overall deadline over all name servers, a short cache time, and only the first few records are read.
/// </summary>
public static class MailExchangerLookupDefaults
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan MaximumCacheTime = TimeSpan.FromMinutes(5);
    public const int Retries = 1;
    public const int MaxExchangers = 10;
}
