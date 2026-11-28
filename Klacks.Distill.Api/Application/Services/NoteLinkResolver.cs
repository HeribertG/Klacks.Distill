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
/// <see cref="RefusalFor"/> names, for a source whose <see cref="LinkFor"/> is null, the refusal the open-link route answers; it never
/// builds a link. A later rule that suppresses links (a mail that fails its authenticity check) must make both give no link and
/// <c>NoOpenLink</c>. Registered as a singleton.
/// </summary>
/// <param name="builders">One builder per source kind</param>
public sealed class NoteLinkResolver(IEnumerable<INoteLinkBuilder> builders)
{
    private readonly Dictionary<SourceKind, INoteLinkBuilder> _builders = builders.ToDictionary(builder => builder.Kind);

    public NoteOpenLink? LinkFor(NoteLinkSource? source) =>
        source is not null && _builders.TryGetValue(source.Kind, out var builder) ? builder.Link(source) : null;

    public string? For(NoteLinkSource? source) => LinkFor(source)?.Url;

    public MailOpenLinkRefusal RefusalFor(NoteLinkSource source)
    {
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
