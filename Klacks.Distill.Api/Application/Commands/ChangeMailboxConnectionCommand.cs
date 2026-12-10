// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Changes server, port, encryption and user name (and, when given, the password) of a password mailbox, after a connection test with
/// exactly these settings worked; otherwise nothing is stored.
/// </summary>
/// <param name="AccountId">The mailbox to change</param>
/// <param name="Input">The new settings; its string form names the type only, never the password</param>
public sealed record ChangeMailboxConnectionCommand(Guid AccountId, MailboxConnectionInput Input) : IRequest<ChangeMailboxConnectionOutcome>;
