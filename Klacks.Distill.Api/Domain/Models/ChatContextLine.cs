// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One earlier message of the same conversation, for the prompt only; lives in memory, never stored.
/// </summary>
public sealed record ChatContextLine(string SenderName, string Text);
