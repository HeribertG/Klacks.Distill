// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Tests the connection of one stored account. The result is null when the account does not exist.
/// </summary>
public sealed record TestSourceAccountConnectionCommand(Guid AccountId) : IRequest<SourceConnectionTestResult?>;
