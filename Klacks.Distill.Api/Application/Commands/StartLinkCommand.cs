// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Starts a new link of a WhatsApp or Signal account.
/// </summary>
/// <param name="Input">The validated body</param>
public sealed record StartLinkCommand(StartLinkInput Input) : IRequest<StartLinkOutcome>;
