// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Stores the owner's own Microsoft application id; it applies at once and wins over the configured id.
/// </summary>
/// <param name="ClientId">The id as typed; surrounding white space is ignored</param>
public sealed record SetMicrosoftSignInClientIdCommand(string? ClientId) : IRequest<SetMicrosoftSignInClientIdResult>;
