// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Asks Microsoft at most once whether the user has finished the sign-in, and stores the account when they have.
/// </summary>
public sealed record CompleteMicrosoftSignInCommand(Guid SignInId) : IRequest<CompleteMicrosoftSignInOutcome>;
