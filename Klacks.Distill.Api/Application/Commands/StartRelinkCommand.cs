// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Starts a re-link of an existing linked-device account that needs one.
/// </summary>
/// <param name="AccountId">The account to re-link</param>
/// <param name="Input">The validated body</param>
public sealed record StartRelinkCommand(Guid AccountId, RelinkInput Input) : IRequest<StartLinkOutcome>;
