// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Lets a stopped helper start again.
/// </summary>
/// <param name="helpers">The supervisor</param>
public sealed class RestartLinkedDeviceHelperCommandHandler(ILinkedDeviceHelpers helpers)
    : IRequestHandler<RestartLinkedDeviceHelperCommand, RestartHelperResult>
{
    public Task<RestartHelperResult> Handle(RestartLinkedDeviceHelperCommand request, CancellationToken cancellationToken) =>
        Task.FromResult(helpers.Restart(request.AccountId));
}
