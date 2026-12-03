// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The one definition of "the assistant's own code" that the assistant guards share: every API file under
/// <c>Application/Assistant</c> and <c>Domain/Services/Assistant</c>, every API file whose name starts with Assistant, IAssistant,
/// Pseudonym, IPseudonym, ClearAssistant or ListAssistant, every API file of the MCP bridge (the folders <c>Application/Mcp</c> and
/// <c>Presentation/Mcp</c>, and every file whose name starts with Mcp, IMcp or DistillMcp, which covers the MCP files of
/// <c>Infrastructure</c>), and a short
/// explicit list of the other files the delivery added. The provider folders (<c>Providers</c>, copied from Klacks.Api and not to be edited) are left out. The set is not taken from a git
/// range, so a guard run needs no history.
/// </summary>
internal static class AssistantCodeFiles
{
    private const char Slash = '/';
    private const string ProvidersSegment = "/Providers/";

    private static readonly string[] Folders =
    [
        "Application/Assistant/", "Domain/Services/Assistant/", "Application/Mcp/", "Presentation/Mcp/",
    ];

    private static readonly string[] NamePrefixes =
        ["Assistant", "IAssistant", "Pseudonym", "IPseudonym", "ClearAssistant", "ListAssistant", "Mcp", "IMcp", "DistillMcp"];

    private static readonly string[] ExplicitNames =
    [
        "SseWriter.cs", "ToolResultMarkers.cs", "ToolsetMembershipConstants.cs", "LLMRetryConstants.cs", "ILlmUsageReader.cs",
        "DistillKnowledgeTopic.cs",
    ];

    internal static IReadOnlyList<string> Paths() => RepositoryPaths.ApiSourceFiles().Where(IsAssistantFile).ToList();

    internal static bool IsAssistantFile(string path)
    {
        var relative = RepositoryPaths.Relative(path).Replace('\\', Slash);
        if (relative.Contains(ProvidersSegment, StringComparison.Ordinal))
        {
            return false;
        }

        var name = Path.GetFileName(path);
        return Folders.Any(folder => relative.StartsWith(folder, StringComparison.Ordinal))
            || NamePrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal))
            || ExplicitNames.Contains(name);
    }
}
