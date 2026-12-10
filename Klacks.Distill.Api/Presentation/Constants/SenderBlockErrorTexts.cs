// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Constants;

/// <summary>
/// Texts of the validation errors of the sender block routes. They name the field and the rule only and never repeat a submitted
/// value or the sender.
/// </summary>
public static class SenderBlockErrorTexts
{
    public const string MessageRefIdKey = "MessageRefId";
    public const string SubjectPhraseKey = "SubjectPhrase";
    public const string WholeDomainKey = "WholeDomain";
    public const string NotAMailNote = "The note is not from a mailbox.";
    public const string ForgedSender = "The sender of this note was judged forged; a rule would hide the genuine sender's mail.";
    public const string SenderNotValid = "The sender of this note has no address a rule can name.";
    public const string DomainOfKnownService =
        "The whole domain of a recognised service cannot be hidden; hide the one address instead.";
    public const string AlreadyExists = "A rule with this sender and subject phrase already exists.";
}
