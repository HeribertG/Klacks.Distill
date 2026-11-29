// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// How a session ended: the helper exited (also after its stdout ended or its stdin broke), it broke the protocol, it was refused
/// (another network, an unsupported major), it missed a deadline (hello, start), Distill stopped it, or Distill's own handling of a
/// line failed (faulted). <see cref="Code"/> is a fixed fault code or null.
/// </summary>
public sealed record HelperSessionEnd(HelperSessionEndKind Kind, string? Code);
