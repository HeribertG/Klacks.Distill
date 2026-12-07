// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Domain.Enums;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The UI's type <c>SourceKind</c> (and through it <c>SOURCE_KINDS</c> and <c>SOURCE_KIND_CHOICES</c>, which the UI type-checks
/// against it) names exactly the values of the API enum, so a new kind cannot reach the guide's navigation or the add dialog switch
/// on one side only.
/// </summary>
[TestFixture]
public sealed partial class SourceKindUiMirrorTests
{
    [Test]
    public void The_ui_union_names_every_enum_value_and_nothing_else()
    {
        var path = Path.Combine(
            Path.GetDirectoryName(RepositoryPaths.ApiRoot())!, "Klacks.Distill.Ui", "src", "app", "domain", "models", "mailboxes",
            "source-kind.type.ts");

        var names = Quoted().Matches(File.ReadAllText(path)).Select(match => match.Groups[1].Value).ToList();

        names.ShouldBe(Enum.GetNames<SourceKind>(), ignoreOrder: true);
    }

    [GeneratedRegex("'([A-Za-z]+)'")]
    private static partial Regex Quoted();
}
