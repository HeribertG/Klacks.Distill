// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Lets a stopped helper start again («Erneut versuchen»).
/// </summary>
/// <param name="AccountId">The linked-device account</param>
public sealed record RestartLinkedDeviceHelperCommand(Guid AccountId) : IRequest<RestartHelperResult>;
