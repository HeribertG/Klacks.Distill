// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// The tripwire for a new source kind: every defined <see cref="SourceKind"/> is either read by a pass (it has a valid pair with a
/// sign-in kind and that pair is a mailbox or a Slack account) or listed below as "not read yet" with a reason. A third kind added to
/// the enum without either fails here, before its accounts are silently skipped.
/// </summary>
[TestFixture]
public class SourceKindCoverageTests
{
    private static readonly Dictionary<SourceKind, string> NotReadYet = new()
    {
        [SourceKind.Telegram] = "The Telegram reader is wired into the pass in Task 8 of plan 1g1; until then the pass records UnsupportedSourceKind.",
    };

    [Test]
    public void Every_defined_source_kind_is_read_by_a_pass_or_listed_as_not_read_yet()
    {
        var uncovered = Enum.GetValues<SourceKind>()
            .Where(kind => !IsReadByAPass(kind) && !NotReadYet.ContainsKey(kind))
            .ToList();

        uncovered.ShouldBeEmpty("Give the kind a pass (mail or chat) or list it in NotReadYet with the reason.");
    }

    private static bool IsReadByAPass(SourceKind kind) =>
        SourceAccountKinds.ValidPairs
            .Where(pair => pair.Kind == kind)
            .Select(pair => new SourceAccount { Kind = pair.Kind, AuthKind = pair.AuthKind })
            .Any(account => SourceAccountKinds.IsMailbox(account) || SourceAccountKinds.IsSlack(account));
}
