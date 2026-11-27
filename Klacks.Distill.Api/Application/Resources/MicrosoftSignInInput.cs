// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Validation;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// What the user enters to add a Microsoft mailbox: a name of their own and the mailbox address, which becomes the IMAP user name.
/// No password: the user signs in on Microsoft's page. The address must hold no space and no control character, because it becomes
/// part of the XOAUTH2 login string. The optional icon key (absent or null = none) is carried to the account that is created when the
/// sign-in completes.
/// </summary>
public sealed class MicrosoftSignInInput
{
    [Required]
    [MaxLength(FieldLimits.NameLength)]
    public string DisplayName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [RegularExpression(MailboxAddressRules.Pattern)]
    [MaxLength(FieldLimits.NameLength)]
    public string MailboxAddress { get; set; } = string.Empty;

    [AccountIconKey]
    public string? IconKey { get; set; }
}
