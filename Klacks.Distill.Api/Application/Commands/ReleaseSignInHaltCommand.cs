// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Releases exactly one more connection test of a mailbox whose sign-in is halted after three rejected passwords.
/// </summary>
/// <param name="AccountId">The mailbox the owner releases</param>
public sealed record ReleaseSignInHaltCommand(Guid AccountId) : IRequest<ReleaseSignInHaltResult>;
