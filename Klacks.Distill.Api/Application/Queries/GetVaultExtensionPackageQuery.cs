// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Queries;

/// <summary>
/// Asks for the full path of the packed vault extension of this installation; the answer is null when the installation has none.
/// </summary>
public sealed record GetVaultExtensionPackageQuery : IRequest<string?>;
