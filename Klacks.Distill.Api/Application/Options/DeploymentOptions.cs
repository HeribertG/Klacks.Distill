// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Options;

/// <summary>
/// The section <c>Distill:Deployment</c>: how this installation is reached. <see cref="DeploymentMode.Local"/> (the default) is the
/// owner's own computer on 127.0.0.1, unchanged; <see cref="DeploymentMode.Internet"/> is a server behind a reverse proxy, which
/// starts only when <c>InternetModeStartupCheck</c> finds every setting in order.
/// </summary>
public sealed class DeploymentOptions
{
    public const string SectionName = "Distill:Deployment";

    /// <summary>Local (default) or Internet.</summary>
    public DeploymentMode Mode { get; set; } = DeploymentMode.Local;

    /// <summary>The public address of the installation, scheme and host only (for example <c>https://distill.example.ch</c>).</summary>
    public string? PublicOrigin { get; set; }

    /// <summary>The binding URLs the API listens on (<c>urls</c>), filled in at the start from the host configuration; not a setting.</summary>
    public string? ListeningUrls { get; set; }

    /// <summary>The network of the reverse proxy in CIDR form; forwarded headers are trusted from this network only.</summary>
    public string? TrustedProxyNetwork { get; set; }

    /// <summary>Where the one-time setup code is written; by default <c>setup-code.txt</c> in the data folder next to the key ring.</summary>
    public string? SetupCodePath { get; set; }

    public bool IsInternet => Mode == DeploymentMode.Internet;

    /// <summary>The public origin in its normalised form (<c>https://host</c> or <c>https://host:port</c>, lower case); null when invalid.</summary>
    public string? NormalizedPublicOrigin => PublicOriginRule.Normalize(PublicOrigin);

    /// <summary>The first address on this computer that Distill listens on (for example <c>http://127.0.0.1:5080</c>); null when there is none.</summary>
    public string? ListeningAddress => DeploymentListeners.FirstLoopbackAddress(ListeningUrls);

    /// <summary>The configured code file, or <c>setup-code.txt</c> in the folder that holds the key ring folder.</summary>
    /// <param name="keyRingPath">The resolved key ring folder</param>
    public string ResolveSetupCodePath(string keyRingPath) =>
        !string.IsNullOrWhiteSpace(SetupCodePath)
            ? SetupCodePath
            : Path.Combine(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(keyRingPath))!, SetupCodeRules.FileName);
}
