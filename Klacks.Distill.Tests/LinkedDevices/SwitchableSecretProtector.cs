// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Tests.LinkedDevices;

/// <summary>
/// A secret protector for tests that can be told to fail every unprotect, as a lost or rotated key ring would.
/// </summary>
/// <param name="inner">The real protector used while unprotecting works</param>
internal sealed class SwitchableSecretProtector(ISecretProtector inner) : ISecretProtector
{
    public bool UnprotectFails { get; set; }

    public string Protect(string plainText) => inner.Protect(plainText);

    public string Unprotect(string protectedText) =>
        UnprotectFails ? throw new CryptographicException("The test key ring is unreadable.") : inner.Unprotect(protectedText);
}
