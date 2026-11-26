// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Deletes one stored account with its message references and notes. The result is false when the account does not exist.
/// </summary>
public sealed record DeleteSourceAccountCommand(Guid AccountId) : IRequest<bool>;
