// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Starts the MiAuth authorisation that renews the token of a stored Misskey account, on its stored host.
/// </summary>
/// <param name="AccountId">Id of the Misskey account</param>
public sealed record StartMisskeyRenewalCommand(Guid AccountId) : IRequest<MisskeyAuthorisationStart>;
