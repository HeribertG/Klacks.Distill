// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// One paired browser extension as the settings list shows it. It never carries the token, its hash or the bound extension origin.
/// </summary>
/// <param name="Id">The device id</param>
/// <param name="Name">The name the extension gave at pairing</param>
/// <param name="CreatedUtc">When the extension was paired</param>
/// <param name="LastUsedUtc">When it last called the server, null when never; written at most once a minute</param>
/// <param name="RevokedUtc">When the owner revoked it, null while it is active</param>
public sealed record VaultDeviceSummary(Guid Id, string Name, DateTime CreatedUtc, DateTime? LastUsedUtc, DateTime? RevokedUtc);
