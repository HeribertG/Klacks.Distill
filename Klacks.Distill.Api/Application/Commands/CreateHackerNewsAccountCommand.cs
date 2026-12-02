// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Checks the user name at the public Hacker News API and stores a new Hacker News account for it.
/// </summary>
public sealed record CreateHackerNewsAccountCommand(HackerNewsAccountInput Input) : IRequest<CreateHackerNewsAccountOutcome>;
