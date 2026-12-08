// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The non-secret service keys a vault entry may carry, the only plaintext the server keeps about an entry: every key of
/// <see cref="KnownServices.All"/> (services recognised in mail) and the lower-case name of every chat kind that has a web login with a
/// password (Slack, Mastodon, Misskey, Hacker News, Discourse). Telegram (sign-in by code), WhatsApp and Signal (linked by QR code) and
/// mailboxes are not offered. The list is also the source of the database check of <c>vault_entry.service_key</c>, so a new key is a
/// pending model change that the next migration carries, and the extension keeps a mirror of it (guarded).
/// </summary>
public static class VaultServiceKeys
{
    private static readonly SourceKind[] PasswordChatKinds =
        [SourceKind.Slack, SourceKind.Mastodon, SourceKind.Misskey, SourceKind.HackerNews, SourceKind.Discourse];

    public static IReadOnlyList<string> ChatKindKeys { get; } = PasswordChatKinds.Select(KeyOf).ToList();

    public static IReadOnlyList<string> All { get; } = KnownServices.All.Select(service => service.Key).Concat(ChatKindKeys).ToList();

    /// <param name="kind">A chat kind</param>
    public static string KeyOf(SourceKind kind) => kind.ToString().ToLowerInvariant();

    /// <param name="key">A key sent by a client</param>
    public static bool IsKnown(string? key) => key is not null && All.Contains(key, StringComparer.Ordinal);
}
