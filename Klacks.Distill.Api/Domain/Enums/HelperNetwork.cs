// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// The network a helper speaks for, as named in its <c>hello</c> line.
/// </summary>
public enum HelperNetwork
{
    WhatsApp = 0,
    Signal = 1,
}
