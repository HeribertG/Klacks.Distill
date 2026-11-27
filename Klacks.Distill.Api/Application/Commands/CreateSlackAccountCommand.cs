// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Checks the pasted user token at Slack and stores a new Slack account for it.
/// </summary>
public sealed record CreateSlackAccountCommand(SlackAccountInput Input) : IRequest<CreateSlackAccountOutcome>;
