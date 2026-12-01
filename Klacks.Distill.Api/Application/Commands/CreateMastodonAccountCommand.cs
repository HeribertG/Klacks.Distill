// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Checks the pasted access token at the owner's Mastodon instance and stores a new Mastodon account for it.
/// </summary>
public sealed record CreateMastodonAccountCommand(MastodonAccountInput Input) : IRequest<CreateMastodonAccountOutcome>;
