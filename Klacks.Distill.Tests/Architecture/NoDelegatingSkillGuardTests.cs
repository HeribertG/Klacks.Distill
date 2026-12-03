// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// No skill calls another skill. The checks of a call (parameters, pseudonym restore, masking, output net) run once, in the invoker of
/// the assistant loop or of the MCP bridge; a skill that fetched the catalogue, the tool runner or the invoker itself could call a
/// skill around them. Documentation lines are not code and are skipped. Proven by a bad sample.
/// </summary>
[TestFixture]
public class NoDelegatingSkillGuardTests
{
    private const string SkillsFolder = "Application/Assistant/Skills/";

    private static readonly string[] Machinery = ["AssistantSkillCatalogue.cs", "AssistantToolRunner.cs", "AssistantSkillInvoker.cs"];

    private static readonly string[] ForbiddenNames = ["AssistantSkillCatalogue", "AssistantToolRunner", "AssistantSkillInvoker"];

    [Test]
    public void No_skill_names_the_catalogue_the_tool_runner_or_the_invoker()
    {
        var files = RepositoryPaths.ApiSourceFiles()
            .Where(path => path.Replace('\\', '/').Contains(SkillsFolder, StringComparison.Ordinal))
            .Where(path => !Machinery.Contains(Path.GetFileName(path)))
            .ToList();

        files.ShouldContain(path => Path.GetFileName(path) == "ExplainDistillSkill.cs");
        files.SelectMany(path => Violations(File.ReadAllText(path)).Select(name => $"{Path.GetFileName(path)}: {name}")).ShouldBeEmpty();
    }

    [Test]
    public void The_guard_detects_a_skill_that_takes_the_catalogue_or_the_runner()
    {
        Violations("public sealed class Sneaky(AssistantSkillCatalogue catalogue)").ShouldBe(["AssistantSkillCatalogue"]);
        Violations("private readonly AssistantToolRunner _runner;").ShouldBe(["AssistantToolRunner"]);
        Violations("var invoker = new AssistantSkillInvoker(logger);").ShouldBe(["AssistantSkillInvoker"]);
    }

    [Test]
    public void The_guard_leaves_documentation_alone()
    {
        Violations("/// <summary>Not the AssistantSkillCatalogue</summary>\n// AssistantToolRunner").ShouldBeEmpty();
    }

    private static List<string> Violations(string source)
    {
        var code = string.Join('\n', source.Split('\n').Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal)));
        return ForbiddenNames.Where(name => code.Contains(name, StringComparison.Ordinal)).ToList();
    }
}
