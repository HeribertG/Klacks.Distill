// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// How many source accounts of one kind exist and when the newest of them was created. Carries no name, host or secret.
/// </summary>
/// <param name="Kind">The kind</param>
/// <param name="Count">Accounts of that kind, enabled or not</param>
/// <param name="LatestCreatedUtc">Creation time of the newest account of that kind</param>
public sealed record SourceKindStat(SourceKind Kind, int Count, DateTime LatestCreatedUtc);
