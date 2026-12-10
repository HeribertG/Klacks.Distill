// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// One note of the note list as the API returns it. The string form shows every member except <see cref="OpenUrl"/> and
/// <see cref="ServiceEntryUrl"/>, which are URLs: a Gmail search URL carries the mailbox address and the Message-ID.
/// <see cref="ServiceKey"/>, <see cref="ServiceName"/> and <see cref="ServiceAuthenticity"/> are the service verdict stored at capture
/// (null for an ordinary mail); a client shows the service as a label only for Verified and shows the warning for Failed.
/// <see cref="ServiceEntryUrl"/> is the fixed https entry page of the service, given only for Verified (like the name): a verified
/// service mail opens the service there, while <see cref="OpenUrl"/> stays the link to the mail. <see cref="Notice"/> is the stored
/// notice of a linked-device note (None otherwise). <see cref="FromMailbox"/> says that the note's account is a mailbox (also for
/// a LinkedIn or Reddit notification mail, whose platform is the service): only such a note offers a sender block rule.
/// <see cref="KnownServiceDomain"/> says that the sender's domain (or a parent domain) belongs to a recognised service, whatever the
/// verdict: such a domain is never hidden as a whole.
/// </summary>
public sealed record NoteListItem(
    Guid MessageRefId,
    Guid SourceAccountId,
    string SourceAccountName,
    MessagePlatform Platform,
    string SenderName,
    string SenderAddress,
    string Subject,
    DateTime ReceivedUtc,
    string Topic,
    string Gist,
    string? ExpectedAction,
    DateOnly? Deadline,
    int Importance,
    NoteKind Kind,
    string Reason,
    NoteGistKind GistKind,
    ChatContext? ChatContext = null,
    bool WithoutAi = false,
    string? OpenUrl = null,
    bool SenderIsBot = false,
    NoteState State = NoteState.Open,
    NoteStateReason? StateReason = null,
    DateTime? DoneUtc = null,
    DateTime? KeptOpenUtc = null,
    SourceReadState SourceReadState = SourceReadState.Unknown,
    DateTime? SourceReadUtc = null,
    NoteOpenLinkKind? OpenLinkKind = null,
    NoteOpenVia? OpenVia = null,
    string? ServiceKey = null,
    string? ServiceName = null,
    ServiceAuthenticity? ServiceAuthenticity = null,
    NoteNotice Notice = NoteNotice.None,
    string? ServiceEntryUrl = null,
    bool FromMailbox = false)
{
    public bool KnownServiceDomain => SenderBlockMatcher.IsKnownServiceDomain(SenderAddress);

    private const string MemberSeparator = ", ";
    private const string Assignment = " = ";

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(MessageRefId)).Append(Assignment).Append(MessageRefId);
        Append(builder, nameof(SourceAccountId), SourceAccountId);
        Append(builder, nameof(SourceAccountName), SourceAccountName);
        Append(builder, nameof(Platform), Platform);
        Append(builder, nameof(SenderName), SenderName);
        Append(builder, nameof(SenderAddress), SenderAddress);
        Append(builder, nameof(Subject), Subject);
        Append(builder, nameof(ReceivedUtc), ReceivedUtc);
        Append(builder, nameof(Topic), Topic);
        Append(builder, nameof(Gist), Gist);
        Append(builder, nameof(ExpectedAction), ExpectedAction);
        Append(builder, nameof(Deadline), Deadline);
        Append(builder, nameof(Importance), Importance);
        Append(builder, nameof(Kind), Kind);
        Append(builder, nameof(Reason), Reason);
        Append(builder, nameof(GistKind), GistKind);
        Append(builder, nameof(ChatContext), ChatContext);
        Append(builder, nameof(WithoutAi), WithoutAi);
        Append(builder, nameof(SenderIsBot), SenderIsBot);
        Append(builder, nameof(State), State);
        Append(builder, nameof(StateReason), StateReason);
        Append(builder, nameof(DoneUtc), DoneUtc);
        Append(builder, nameof(KeptOpenUtc), KeptOpenUtc);
        Append(builder, nameof(SourceReadState), SourceReadState);
        Append(builder, nameof(SourceReadUtc), SourceReadUtc);
        Append(builder, nameof(OpenLinkKind), OpenLinkKind);
        Append(builder, nameof(OpenVia), OpenVia);
        Append(builder, nameof(ServiceKey), ServiceKey);
        Append(builder, nameof(ServiceName), ServiceName);
        Append(builder, nameof(ServiceAuthenticity), ServiceAuthenticity);
        Append(builder, nameof(Notice), Notice);
        Append(builder, nameof(FromMailbox), FromMailbox);
        Append(builder, nameof(KnownServiceDomain), KnownServiceDomain);
        return true;
    }

    private static void Append(StringBuilder builder, string name, object? value) =>
        builder.Append(MemberSeparator).Append(name).Append(Assignment).Append(value);
}
