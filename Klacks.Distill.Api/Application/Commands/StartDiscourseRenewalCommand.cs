// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Starts the device authorisation that renews the key of a stored Discourse account, on its stored host and with its stored client id.
/// </summary>
/// <param name="AccountId">Id of the Discourse account</param>
public sealed record StartDiscourseRenewalCommand(Guid AccountId) : IRequest<DiscourseAuthorisationStart>;
