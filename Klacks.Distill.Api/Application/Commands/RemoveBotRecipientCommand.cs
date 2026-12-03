// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Removes the paired chat and keeps the bot token.
/// </summary>
public sealed record RemoveBotRecipientCommand : IRequest;
