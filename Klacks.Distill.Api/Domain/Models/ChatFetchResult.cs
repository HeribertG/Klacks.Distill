// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// What one read of a chat account returned.
/// </summary>
/// <param name="Messages">The captured messages, oldest first, at most the per-pass cap</param>
/// <param name="Cursors">The complete new cursor set of the account; store it only after the references of the messages were stored</param>
/// <param name="LastError">The account's state for the UI (<c>SourceAccountErrors</c>), null when everything worked</param>
/// <param name="SignInRequired">True when the provider refused the token; then nothing else counts and the cursors must not be stored</param>
/// <param name="SkippedFirstRun">Messages of the first-run window dropped on purpose (only on the first pass of an account)</param>
public sealed record ChatFetchResult(
    IReadOnlyList<SourceMessage> Messages, IReadOnlyList<ChatCursor> Cursors, string? LastError, bool SignInRequired, int SkippedFirstRun);
