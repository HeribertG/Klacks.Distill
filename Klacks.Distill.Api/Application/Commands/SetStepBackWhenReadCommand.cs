// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Switches for one account of any kind whether its notes step back once the owner has read the message in its source.
/// </summary>
/// <param name="AccountId">The account</param>
/// <param name="Enabled">True: read notes step back (the default); false: no read state is asked for this account</param>
public sealed record SetStepBackWhenReadCommand(Guid AccountId, bool Enabled) : IRequest<SetStepBackWhenReadResult>;
