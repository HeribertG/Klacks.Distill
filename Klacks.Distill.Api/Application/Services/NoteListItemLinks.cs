// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Adds to a listed note the link that opens its message in the original application (only from <see cref="NoteLinkResolver.LinkFor"/>),
/// and for a Verified service mail the service's name and fixed entry page from <see cref="KnownServices"/>; a forged mail gets
/// neither. The one place for this, used by the note list and by the recheck of one note.
/// </summary>
public static class NoteListItemLinks
{
    /// <param name="item">The note as the repository read it</param>
    /// <param name="source">The stored link source of the note, or null when it has none</param>
    /// <param name="links">Builds the open links per source kind</param>
    public static NoteListItem Apply(NoteListItem item, NoteLinkSource? source, NoteLinkResolver links)
    {
        var link = links.LinkFor(source);
        var service = item.ServiceAuthenticity == ServiceAuthenticity.Verified ? KnownServices.ByKey(item.ServiceKey) : null;
        return item with
        {
            OpenUrl = link?.Url, OpenLinkKind = link?.Kind, OpenVia = link?.Via,
            ServiceName = service?.DisplayName, ServiceEntryUrl = service?.EntryUrl,
        };
    }
}
