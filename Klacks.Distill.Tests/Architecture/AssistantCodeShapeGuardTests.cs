// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The code-policy rules "one top-level type per file, named like the file" and "no magic numbers" for the assistant's own code (the
/// file set of <see cref="AssistantCodeFiles"/>), which Klacks.Distill checks nowhere else: the linked-device guard is scoped to its
/// own folder by name. A numeric literal other than 0 and 1 is allowed only inside a <c>const</c> or <c>static readonly</c>
/// declaration or in an enum file; strings, characters and comments are removed first, raw strings across lines as well. The first
/// line of every file (the copyright header) is already enforced for the whole API by <c>CopyrightHeaderGuardTests</c>. Both rules
/// are proven by bad samples. Known limit: a number inside the hole of an interpolated string is not seen.
/// </summary>
[TestFixture]
public class AssistantCodeShapeGuardTests
{
    private const int MinimumFiles = 110;

    [Test]
    public void Every_assistant_file_holds_one_top_level_type_named_like_the_file()
    {
        var offenders = AssistantCodeFiles.Paths()
            .Select(path => (Path: path, Types: AssistantCodeShapeRules.TopLevelTypeNames(File.ReadAllText(path))))
            .Where(file => file.Types.Count != 1 || file.Types[0] != Path.GetFileNameWithoutExtension(file.Path).Split('{')[0])
            .Select(file => RepositoryPaths.Relative(file.Path))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void No_assistant_file_holds_a_magic_number()
    {
        var offenders = AssistantCodeFiles.Paths()
            .SelectMany(path => AssistantCodeShapeRules.MagicNumberLines(File.ReadAllText(path)).Select(line => $"{RepositoryPaths.Relative(path)}:{line}"))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void The_guard_sees_the_assistant_files()
    {
        var names = AssistantCodeFiles.Paths().Select(Path.GetFileName).ToList();

        names.Count.ShouldBeGreaterThanOrEqualTo(MinimumFiles);
        names.ShouldContain("AssistantController.cs");
        names.ShouldContain("AssistantTurnService.cs");
        names.ShouldContain("PseudonymSession.cs");
        names.ShouldContain("ListNotesSkill.cs");
        names.ShouldContain("ToolResultFormatter.cs");
        names.ShouldContain("SseWriter.cs");
        names.ShouldContain("AssistantReadRepository.cs");
        names.ShouldNotContain("AnthropicProvider.cs");
        names.ShouldNotContain("ILLMProvider.cs");
    }

    [TestCase("public sealed class A;\npublic sealed class B;", "A,B")]
    [TestCase("public interface IA;\npublic record B(int X);", "IA,B")]
    [TestCase("public readonly record struct Match(int Index);", "Match")]
    [TestCase("internal readonly record struct Replacement(int Index);", "Replacement")]
    [TestCase("public record class Item(int Id);", "Item")]
    [TestCase("public enum Kind { A }\npublic static class Helper { }", "Kind,Helper")]
    [TestCase("public sealed class Outer\n{\n    private sealed class Inner { }\n}", "Outer")]
    [TestCase("public sealed class Outer\n{\n    private const string Text = \"\"\"\npublic class Fake\n\"\"\";\n}", "Outer")]
    public void The_type_rule_names_every_top_level_type(string source, string expected)
    {
        AssistantCodeShapeRules.TopLevelTypeNames(source).ShouldBe(expected.Split(','));
    }

    [TestCase("class C { void M() { var limit = 42; } }", true)]
    [TestCase("class C { void M() { var seconds = TimeSpan.FromSeconds(30); } }", true)]
    [TestCase("class C { void M(int take = 20) { } }", true)]
    [TestCase("class C { void M(string s) { var x = s[..3]; } }", true)]
    [TestCase("class C { void M() { var share = 2.5m; } }", true)]
    [TestCase("class C { void M() { var mask = 0x100; } }", true)]
    [TestCase("class C { void M() { var flags = 0b101; } }", true)]
    [TestCase("class C { void M() { var big = 7L; } }", true)]
    [TestCase("class C { void M() { var none = 0; var one = 1L; var back = -1; var empty = 0x0; } }", false)]
    [TestCase("class C { private const int Limit = 42; }", false)]
    [TestCase("class C { private const int Limit =\n    42; }", false)]
    [TestCase("class C { private static readonly int[] Sizes = [2, 3, 5]; }", false)]
    [TestCase("class C { private static readonly Dictionary<string, int> Sizes = new() { [\"a\"] = 2, [\"b\"] = 3 }; }", false)]
    [TestCase("class C { void M() { var text = \"0x100 and 42\"; var c = '7'; } }", false)]
    [TestCase("class C { const string Prompt = \"\"\"\n    use NAME-0003 and 42\n    \"\"\"; }", false)]
    [TestCase("class C { void M() { var text = @\"line 42\nline 43\"; } }", false)]
    [TestCase("class C { void M() { var name = Item2; /* 42 */ } }", false)]
    [TestCase("enum E\n{\n    A = 2,\n    B = 3,\n}", false)]
    [TestCase("class C { void M() { var text = \"\"\"\n    NAME-0003\n    \"\"\"; var limit = 42; } }", true)]
    public void The_number_rule_sees_literals_outside_constants_and_ignores_strings_and_comments(string source, bool offends)
    {
        AssistantCodeShapeRules.MagicNumberLines(source).Any().ShouldBe(offends);
    }

    [Test]
    public void The_number_rule_reports_the_line_of_the_literal()
    {
        AssistantCodeShapeRules.MagicNumberLines("class C\n{\n    void M()\n    {\n        var limit = 42;\n    }\n}").ShouldBe([5]);
    }
}
