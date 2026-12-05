// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Reads whether an authenticator is set up, how many recovery codes are left, and whether replacing it needs a current code.
/// </summary>
/// <param name="SessionAuthMethod">How the session of the request was opened</param>
public sealed record GetSecondFactorStatusQuery(OwnerAuthMethod SessionAuthMethod) : IRequest<SecondFactorStatusResponse>;