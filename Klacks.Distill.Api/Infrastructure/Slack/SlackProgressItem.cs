// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <summary>
/// One item a cursor met in a pass: its timestamp, and the external id of the candidate it became, or null when a rule skipped it
/// (own message, bot, edit event, already stored, outside a thread, ...). A cursor advances over an unbroken run of handled items.
/// </summary>
internal sealed record SlackProgressItem(string Ts, string? ExternalId);
