// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// A reviewed copy of a service's DMARC record: the policy for the domain itself (<paramref name="Policy"/>, <c>p</c>), for its
/// sub-domains (<paramref name="SubdomainPolicy"/>, <c>sp</c>), the percentage, the day it was checked and where. Never looked up at
/// runtime.
/// </summary>
public sealed record EnforcingDmarcPolicy(
    string Domain, string Policy, string SubdomainPolicy, int Percent, DateOnly CheckedOn, string Source);
