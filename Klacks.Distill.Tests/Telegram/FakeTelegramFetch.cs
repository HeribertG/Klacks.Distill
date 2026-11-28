// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Telegram;

/// <summary>
/// One message the fake Telegram handed out: the call that returned it, the chat's peer key, its id and its date, so a test can prove
/// which messages a pass fetched at all.
/// </summary>
internal sealed record FakeTelegramFetch(string Call, string PeerKey, int Id, DateTime DateUtc);
