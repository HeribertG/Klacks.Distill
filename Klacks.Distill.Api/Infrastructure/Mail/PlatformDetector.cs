// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Mail;

/// <summary>
/// Recognises notification mails of platforms that offer no read API, from the sender's domain.
/// </summary>
internal static class PlatformDetector
{
    private const char AddressSeparator = '@';
    private const char DomainSeparator = '.';

    private static readonly (string Domain, MessagePlatform Platform)[] KnownDomains =
    [
        ("linkedin.com", MessagePlatform.LinkedIn),
        ("redditmail.com", MessagePlatform.Reddit),
        ("reddit.com", MessagePlatform.Reddit),
    ];

    internal static MessagePlatform Detect(string senderAddress)
    {
        var separatorIndex = senderAddress.LastIndexOf(AddressSeparator);
        if (separatorIndex < 0)
        {
            return MessagePlatform.Mail;
        }

        var domain = senderAddress[(separatorIndex + 1)..];
        foreach (var (knownDomain, platform) in KnownDomains)
        {
            if (domain.Equals(knownDomain, StringComparison.OrdinalIgnoreCase)
                || domain.EndsWith(DomainSeparator + knownDomain, StringComparison.OrdinalIgnoreCase))
            {
                return platform;
            }
        }

        return MessagePlatform.Mail;
    }
}
