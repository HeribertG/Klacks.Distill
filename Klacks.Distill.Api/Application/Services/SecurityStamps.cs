// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Creates a new random security stamp (hexadecimal text of <see cref="OwnerAccountDefaults.SecurityStampBytes"/> random bytes).
/// </summary>
internal static class SecurityStamps
{
    internal static string New() => Convert.ToHexString(RandomNumberGenerator.GetBytes(OwnerAccountDefaults.SecurityStampBytes));
}
