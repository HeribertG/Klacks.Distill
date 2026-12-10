// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Switches for one account whether its notes step back once the owner has answered the mail in its source.
/// </summary>
/// <param name="AccountId">The account</param>
/// <param name="Enabled">True: answered notes step back (the default); false: an answered note stays open and says so</param>
public sealed record SetStepBackWhenAnsweredCommand(Guid AccountId, bool Enabled) : IRequest<SetStepBackWhenAnsweredResult>;
