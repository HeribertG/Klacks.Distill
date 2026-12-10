// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Removes a sender block rule; messages it held back earlier do not come back.
/// </summary>
/// <param name="Id">The rule</param>
public sealed record DeleteSenderBlockRuleCommand(Guid Id) : IRequest<bool>;
