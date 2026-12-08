// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.LinkedDevices.Install;

/// <summary>
/// A readable stream that does not tell its length, so a response built on it carries no <c>Content-Length</c>.
/// </summary>
internal sealed class UnknownLengthStream(byte[] bytes) : MemoryStream(bytes)
{
    public override bool CanSeek => false;
}
