// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Mime;

namespace Klacks.Distill.Api.Presentation.Constants;

/// <summary>
/// The answer of the vault extension download: a zip, offered as a file with <see cref="FileName"/>.
/// </summary>
public static class VaultExtensionDownload
{
    public const string MediaType = MediaTypeNames.Application.Zip;
    public const string FileName = "distill-vault-extension.zip";
}
