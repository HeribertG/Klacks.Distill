// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One earlier message of the same conversation, for the prompt only; lives in memory, never stored. <see cref="ExternalId"/> is the
/// earlier message's own external id (conversation and timestamp), so a message excluded from AI can be recognised and kept out of
/// every model request; it never reaches the prompt.
/// </summary>
public sealed record ChatContextLine(string ExternalId, string SenderName, string Text);
