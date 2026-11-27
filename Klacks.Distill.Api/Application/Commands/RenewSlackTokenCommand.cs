// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Replaces the user token of a Slack account after checking that it belongs to the same workspace and Slack user.
/// </summary>
/// <param name="AccountId">Id of the Slack account</param>
/// <param name="UserToken">The new token as pasted; a secret, never logged or returned</param>
public sealed record RenewSlackTokenCommand(Guid AccountId, string UserToken) : IRequest<RenewSlackTokenOutcome>;
