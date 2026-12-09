// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Infrastructure.Vault;

/// <summary>
/// The packed vault extension of this installation: the configured path, resolved against the content root when it is relative, as
/// long as a file lies there. The path comes from the configuration only, never from a request.
/// </summary>
/// <param name="options">The section <c>Distill:VaultExtension</c></param>
/// <param name="environment">Gives the content root a relative path is resolved against</param>
public sealed class VaultExtensionPackage(IOptions<VaultExtensionOptions> options, IHostEnvironment environment) : IVaultExtensionPackage
{
    public string? FindPath()
    {
        var configured = options.Value.ZipPath;
        if (string.IsNullOrWhiteSpace(configured))
        {
            return null;
        }

        var path = Path.GetFullPath(configured, environment.ContentRootPath);
        return File.Exists(path) ? path : null;
    }
}
