// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The retention predicates exist once: the note list hides expired notes through <c>NoteExpiry</c> (it never compares
/// <c>ExpiresUtc</c> itself), and the purge decides chat or mail through the one list of chat kinds in <c>SourceAccountKinds</c> (it
/// never spells the chat kinds itself).
/// </summary>
[TestFixture]
public class RetentionPredicateGuardTests
{
    private const string ExpiresProperty = "ExpiresUtc";

    private static readonly string[] ChatKindLiterals = ["SourceKind.Slack", "SourceKind.Telegram", "SourceKind.WhatsApp", "SourceKind.Signal", "SourceKind.Mastodon", "SourceKind.HackerNews", "SourceKind.Discourse", "SourceKind.Misskey"];

    [Test]
    public void The_note_list_hides_expired_notes_only_through_the_one_expiry_predicate() =>
        Source("NoteRowQuery.cs").ShouldNotContain(ExpiresProperty);

    [TestCase("MessagePurgeRepository.cs")]
    [TestCase("NotePurgeRule.cs")]
    public void The_purge_never_spells_the_chat_kinds_itself(string fileName)
    {
        var source = Source(fileName);

        ChatKindLiterals.Where(source.Contains).ShouldBeEmpty();
    }

    private static string Source(string fileName) =>
        File.ReadAllText(RepositoryPaths.ApiSourceFiles().Single(path => Path.GetFileName(path) == fileName));
}
