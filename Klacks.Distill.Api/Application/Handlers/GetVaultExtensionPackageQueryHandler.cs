// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Finds the packed vault extension of this installation.
/// </summary>
/// <param name="package">Knows where the zip of the release lies</param>
public sealed class GetVaultExtensionPackageQueryHandler(IVaultExtensionPackage package)
    : IRequestHandler<GetVaultExtensionPackageQuery, string?>
{
    public Task<string?> Handle(GetVaultExtensionPackageQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(package.FindPath());
}
