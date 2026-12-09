// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Options;

/// <summary>
/// The section <c>Distill:VaultExtension</c>: where the packed browser extension of the channel vault lies, the zip the owner downloads
/// in the settings. <see cref="ZipPath"/> is absolute or relative to the content root; the release build puts the zip at the default
/// place next to the API, a development checkout has none.
/// </summary>
public sealed class VaultExtensionOptions
{
    public const string SectionName = "Distill:VaultExtension";

    public const string DefaultZipPath = "vault-extension/distill-vault-extension.zip";

    public string ZipPath { get; set; } = DefaultZipPath;
}
