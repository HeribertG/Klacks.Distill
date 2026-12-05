// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Reads whether an authenticator is set up and how many recovery codes are left.
/// </summary>
public sealed record GetSecondFactorStatusQuery : IRequest<SecondFactorStatusResponse>;