// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Asks Telegram for a new login code of a waiting sign-in.
/// </summary>
public sealed record ResendTelegramCodeCommand(Guid SignInId) : IRequest<ResendTelegramCodeOutcome>;
