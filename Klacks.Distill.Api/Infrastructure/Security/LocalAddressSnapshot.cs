// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace Klacks.Distill.Api.Infrastructure.Security;

/// <summary>
/// The own addresses as they were read at one moment.
/// </summary>
/// <param name="Addresses">The addresses of the own network interfaces</param>
/// <param name="ReadAt">When they were read</param>
public sealed record LocalAddressSnapshot(HashSet<IPAddress> Addresses, DateTimeOffset ReadAt);
