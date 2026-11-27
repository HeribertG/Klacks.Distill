// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

public static class MailboxProposalDefaults
{
    public const int ImapTlsPort = 993;
    public const string DerivedHostPrefix = "imap.";
    public const char AddressSeparator = '@';
    public const char DomainLabelSeparator = '.';
    public const string MicrosoftProviderName = "Microsoft (Outlook.com, Hotmail, Live, MSN)";
    public const string MicrosoftConsumerDomainPattern = @"^(outlook|hotmail|live|msn)\.(com|[a-z]{2}|(co|com)\.[a-z]{2})$";
    public const string DomainPattern = @"^(?=.{1,253}$)[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?(\.[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?)+$";
    public const string ForbiddenCharacterPattern = @"[\s\p{C}]";
}
