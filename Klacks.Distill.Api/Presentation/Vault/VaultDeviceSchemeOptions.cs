// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Authentication;

namespace Klacks.Distill.Api.Presentation.Vault;

/// <summary>
/// The options of the vault device-token scheme; it has none of its own beyond the framework's scheme options.
/// </summary>
public sealed class VaultDeviceSchemeOptions : AuthenticationSchemeOptions;
