// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Sets or clears the icon of an account of any kind.
/// </summary>
/// <param name="AccountId">The account</param>
/// <param name="IconKey">One of the allowed keys, or null to clear the icon (default by kind)</param>
public sealed record SetAccountIconCommand(Guid AccountId, string? IconKey) : IRequest<SetAccountIconResult>;
