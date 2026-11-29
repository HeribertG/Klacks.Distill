// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Options;

/// <summary>
/// Where the helper of one network is and the SHA-256 (hex) its file must have (design D8). The add-on's install script writes both.
/// </summary>
public sealed class HelperBinaryOptions
{
    public string? Path { get; set; }

    public string? Sha256 { get; set; }
}
