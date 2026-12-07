// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Infrastructure.Mail;

/// <summary>
/// Recognises notification mails of platforms that offer no read API, from the sender's domain. The domains are
/// <see cref="SourceAccountKinds.MailSenderDomains"/>, the same table the rule on which platforms a mailbox may carry reads. The
/// domain is compared exactly as the service claim compares it: normalised by <see cref="MailDomain.Normalize"/> and matched by
/// <see cref="ServiceDomainRule.Belongs"/>, so a domain the normalisation refuses gives no platform. Only a mail with exactly one
/// From address gets a platform; with several, or none, it is plain mail.
/// </summary>
internal static class PlatformDetector
{
    private const char AddressSeparator = '@';
    private const int SingleFromAddress = 1;

    /// <param name="fromAddresses">The addresses of all From mailboxes of the mail</param>
    internal static MessagePlatform Detect(IReadOnlyList<string> fromAddresses) =>
        fromAddresses.Count == SingleFromAddress ? Detect(fromAddresses[0]) : MessagePlatform.Mail;

    /// <param name="senderAddress">The address of the single From mailbox</param>
    internal static MessagePlatform Detect(string senderAddress)
    {
        var separatorIndex = senderAddress.LastIndexOf(AddressSeparator);
        if (separatorIndex < 0)
        {
            return MessagePlatform.Mail;
        }

        var domain = MailDomain.Normalize(senderAddress[(separatorIndex + 1)..]);
        foreach (var (knownDomain, platform) in SourceAccountKinds.MailSenderDomains)
        {
            if (ServiceDomainRule.Belongs(domain, [knownDomain]))
            {
                return platform;
            }
        }

        return MessagePlatform.Mail;
    }
}
