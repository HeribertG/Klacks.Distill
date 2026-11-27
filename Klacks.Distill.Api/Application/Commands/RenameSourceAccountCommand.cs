// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Gives an account of any kind a new display name.
/// </summary>
/// <param name="AccountId">The account</param>
/// <param name="DisplayName">The new name as received; the handler cleans it</param>
public sealed record RenameSourceAccountCommand(Guid AccountId, string DisplayName) : IRequest<RenameSourceAccountResult>;
