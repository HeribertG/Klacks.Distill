// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// A rule that takes every open action away from a note (decision D24; the planned rule is "a mail that fails its authenticity check
/// gets no open button"). <see cref="Services.NoteLinkResolver"/> asks it first, for the list's link and for the open-link route's
/// refusal alike, so a blocked note never offers a link nor a set-up. One is registered: <see cref="Services.ForgedServiceMailLinkBlocker"/> (a mail whose stored service verdict is Failed).
/// </summary>
public interface INoteLinkBlocker
{
    bool Blocks(NoteLinkSource source);
}
