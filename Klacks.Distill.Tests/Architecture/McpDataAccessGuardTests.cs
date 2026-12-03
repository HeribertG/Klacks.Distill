// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The MCP bridge reads Distill's data through the assistant skills only. The code of the bridge in <c>Application/Mcp</c> and
/// <c>Presentation/Mcp</c> never names the database context, the message references, the note query or a repository other than the
/// three of the bridge itself (tokens, settings, call log), so a note cannot reach a tool around the masking and the exclusion rules of
/// the skills. Documentation lines are not code and are skipped. Proven by bad samples.
/// </summary>
[TestFixture]
public class McpDataAccessGuardTests
{
    private static readonly string[] ScannedFolders = ["Application/Mcp/", "Presentation/Mcp/"];
    private static readonly string[] AllowedRepositories = ["IMcpTokenRepository", "IMcpSettingsRepository", "IMcpCallLogRepository"];
    private static readonly string[] ForbiddenNames = ["DistillDbContext", "MessageRefs", "NoteRowQuery"];
    private static readonly Regex Repository = new(@"\bI\w+Repository\b", RegexOptions.Compiled, TimeSpan.FromSeconds(5));

    [Test]
    public void The_bridge_names_no_database_context_no_note_query_and_no_foreign_repository()
    {
        var files = RepositoryPaths.ApiSourceFiles()
            .Where(path => ScannedFolders.Any(folder => path.Replace('\\', '/').Contains(folder, StringComparison.Ordinal)))
            .ToList();

        files.ShouldContain(path => Path.GetFileName(path) == "McpSkillCallHandler.cs");
        files.ShouldContain(path => Path.GetFileName(path) == "McpEndpointHandlers.cs");
        files.SelectMany(path => Violations(File.ReadAllText(path)).Select(name => $"{Path.GetFileName(path)}: {name}")).ShouldBeEmpty();
    }

    [Test]
    public void The_guard_detects_the_context_the_note_query_and_a_foreign_repository()
    {
        Violations("private readonly DistillDbContext _db;").ShouldBe(["DistillDbContext"]);
        Violations("var rows = new NoteRowQuery();").ShouldBe(["NoteRowQuery"]);
        Violations("IMessageRepository repository, IMcpTokenRepository tokens").ShouldBe(["IMessageRepository"]);
    }

    [Test]
    public void The_guard_leaves_the_three_repositories_of_the_bridge_and_documentation_alone()
    {
        Violations("IMcpTokenRepository a, IMcpSettingsRepository b, IMcpCallLogRepository c").ShouldBeEmpty();
        Violations("/// <summary>Never reads MessageRefs or DistillDbContext</summary>\n// IMessageRepository").ShouldBeEmpty();
    }

    private static List<string> Violations(string source)
    {
        var code = string.Join('\n', source.Split('\n').Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal)));
        return ForbiddenNames.Where(name => code.Contains(name, StringComparison.Ordinal))
            .Concat(Repository.Matches(code).Select(match => match.Value).Where(name => !AllowedRepositories.Contains(name)).Distinct())
            .ToList();
    }
}
