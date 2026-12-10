// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Picks the link builder of a source kind (one per kind: Slack, Telegram, mail). It is the single decision point for whether a note
/// may offer an open action and of which kind: the note list and the open-link route both ask <see cref="LinkFor"/>, and a later
/// rule that suppresses every open action (a mail that fails its authenticity check) belongs here and nowhere else. A kind without a
/// builder or a missing source gives null, and the UI shows no open button. <see cref="For"/> gives the direct address only.
/// <see cref="RefusalFor"/> names, for a source whose <see cref="LinkFor"/> is null or only offers the setup of the open links
/// (<see cref="NoteOpenVia.SetUp"/>), the refusal the open-link route answers; it never builds a link. Both ask <see cref="IsBlocked"/> first, so a rule that suppresses links (a mail that fails its authenticity check)
/// lives in one <see cref="INoteLinkBlocker"/> and makes both give no link and <c>NoOpenLink</c> (never a set-up offer). Registered
/// as a singleton.
/// </summary>
/// <param name="builders">One builder per source kind</param>
/// <param name="blocker">The rule that takes every open action away from a note; the registered <see cref="ForgedServiceMailLinkBlocker"/>; none (nothing blocked) when a test constructs the resolver without one</param>
public sealed class NoteLinkResolver(IEnumerable<INoteLinkBuilder> builders, INoteLinkBlocker? blocker = null)
{
    private readonly Dictionary<SourceKind, INoteLinkBuilder> _builders = builders.ToDictionary(builder => builder.Kind);

    public bool IsBlocked(NoteLinkSource source) => blocker?.Blocks(source) == true;

    public NoteOpenLink? LinkFor(NoteLinkSource? source) =>
        source is not null && !IsBlocked(source) && _builders.TryGetValue(source.Kind, out var builder) ? builder.Link(source) : null;

    public string? For(NoteLinkSource? source) => LinkFor(source)?.Url;

    public MailOpenLinkRefusal RefusalFor(NoteLinkSource source)
    {
        if (IsBlocked(source))
        {
            return MailOpenLinkRefusal.NoOpenLink;
        }

        if (source.Kind != SourceKind.Imap)
        {
            return MailOpenLinkRefusal.NotMailNote;
        }

        if (source.AuthKind != SourceAuthKind.MicrosoftOAuth || InternetMessageIdRule.Normalize(source.InternetMessageId) is null)
        {
            return MailOpenLinkRefusal.NoOpenLink;
        }

        return source.OpenLinkState switch
        {
            MailOpenLinkState.NotSetUp => MailOpenLinkRefusal.OpenLinksNotSetUp,
            MailOpenLinkState.NeedsRenewal => MailOpenLinkRefusal.OpenLinksNeedRenewal,
            _ => MailOpenLinkRefusal.NoOpenLink,
        };
    }
}
