// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Sets or clears the owner's "do not ask again" for the open links in Outlook of one Microsoft mailbox.
/// </summary>
/// <param name="AccountId">The Microsoft mailbox</param>
/// <param name="Declined">True: the notes open Outlook on the web at the inbox instead of offering the setup; false: offer it again</param>
public sealed record SetOpenLinksDeclinedCommand(Guid AccountId, bool Declined) : IRequest<SetOpenLinksDeclinedResult>;
