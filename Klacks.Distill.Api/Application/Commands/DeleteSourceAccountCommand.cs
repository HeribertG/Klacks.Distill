// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Deletes one stored account with its message references and notes. The outcome says whether the account existed and, for a Telegram
/// account, whether its Telegram session was ended first.
/// </summary>
public sealed record DeleteSourceAccountCommand(Guid AccountId) : IRequest<DeleteSourceAccountOutcome>;
