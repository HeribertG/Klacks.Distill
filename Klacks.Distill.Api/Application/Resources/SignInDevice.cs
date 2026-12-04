// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// Where a sign-in came from, as stored with the new session: the device in the closed vocabulary and the client address.
/// </summary>
/// <param name="Platform">The platform named from the User-Agent</param>
/// <param name="Browser">The browser named from the User-Agent</param>
/// <param name="Ip">The client address (after the trusted proxy), or null when the server does not know it</param>
public sealed record SignInDevice(DevicePlatform Platform, DeviceBrowser Browser, string? Ip);
