// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

public sealed record DistillOutcome(DistilledNote? Note, int InputTokens, int OutputTokens);
