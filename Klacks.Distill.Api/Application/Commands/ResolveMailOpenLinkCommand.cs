// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Asks for the address that opens the message of one note in its original application, at the moment the user pressed the button.
/// A command because it may rotate the stored refresh token and mark the open links for renewal.
/// </summary>
/// <param name="MessageRefId">The message reference id of the note</param>
public sealed record ResolveMailOpenLinkCommand(Guid MessageRefId) : IRequest<ResolveMailOpenLinkOutcome>;
