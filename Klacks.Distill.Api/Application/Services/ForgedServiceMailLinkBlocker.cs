// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The rule that takes every open action away from a mail whose stored service verdict is Failed (owner decision: a forged mail never
/// gets an open button; design O1: also no mailbox link and no set-up offer). Asked by <see cref="NoteLinkResolver"/> for the list
/// and for the open-link route alike. Registered as a singleton.
/// </summary>
public sealed class ForgedServiceMailLinkBlocker : INoteLinkBlocker
{
    public bool Blocks(NoteLinkSource source) => source.ServiceAuthenticity == ServiceAuthenticity.Failed;
}
