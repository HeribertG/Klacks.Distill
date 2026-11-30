// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

public class LlmUsageDay
{
    public DateOnly Day { get; set; }

    public int InputTokens { get; set; }

    public int OutputTokens { get; set; }

    public int WebSearches { get; set; }
}
