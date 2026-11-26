// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The status of a credential lookup, with the credential when it is <see cref="MailboxCredentialStatus.Resolved"/>. A class, not a
/// record, so that its text form never shows the credential.
/// </summary>
public sealed class MailboxCredentialResolution
{
    private MailboxCredentialResolution(MailboxCredentialStatus status, MailboxCredential? credential)
    {
        Status = status;
        Credential = credential;
    }

    public MailboxCredentialStatus Status { get; }

    public MailboxCredential? Credential { get; }

    public static MailboxCredentialResolution Resolved(MailboxCredential credential) => new(MailboxCredentialStatus.Resolved, credential);

    public static MailboxCredentialResolution Unresolved(MailboxCredentialStatus status) => new(status, null);
}
