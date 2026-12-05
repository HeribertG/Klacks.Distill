// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Lists the passkeys of the owner, the oldest first.
/// </summary>
public sealed record ListPasskeysQuery : IRequest<IReadOnlyList<PasskeyResource>>;
