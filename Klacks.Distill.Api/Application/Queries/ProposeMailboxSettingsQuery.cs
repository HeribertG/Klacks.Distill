// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Asks for the proposed mailbox settings of an address; the answer is null when the address is not usable.
/// </summary>
/// <param name="Address">The mail address as typed by the user</param>
public sealed record ProposeMailboxSettingsQuery(string Address) : IRequest<MailboxProposal?>;
