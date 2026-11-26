// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

public sealed record SourceFetchResult(long UidValidity, IReadOnlyList<SourceMessage> Messages);
