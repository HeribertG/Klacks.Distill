// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

public sealed record DistilledNote(
    string Topic,
    string Gist,
    string? ExpectedAction,
    DateOnly? Deadline,
    int Importance,
    string Reason,
    string Language);
