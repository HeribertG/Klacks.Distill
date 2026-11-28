// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Infrastructure.Mail;

/// <summary>
/// Recognises notification mails of platforms that offer no read API, from the sender's domain. The domains are
/// <see cref="SourceAccountKinds.MailSenderDomains"/>, the same table the rule on which platforms a mailbox may carry reads.
/// </summary>
internal static class PlatformDetector
{
    private const char AddressSeparator = '@';
    private const char DomainSeparator = '.';

    internal static MessagePlatform Detect(string senderAddress)
    {
        var separatorIndex = senderAddress.LastIndexOf(AddressSeparator);
        if (separatorIndex < 0)
        {
            return MessagePlatform.Mail;
        }

        var domain = senderAddress[(separatorIndex + 1)..];
        foreach (var (knownDomain, platform) in SourceAccountKinds.MailSenderDomains)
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
