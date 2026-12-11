// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The result of a change of the list of approved private destinations.
/// </summary>
/// <param name="Outcome">Saved, or why the change was refused</param>
/// <param name="Entry">The stored entry; null when refused or removed</param>
public sealed record PrivateDestinationWriteResult(PrivateDestinationWriteOutcome Outcome, PrivateDestinationSummary? Entry = null);
