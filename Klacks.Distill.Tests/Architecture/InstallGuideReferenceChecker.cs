// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// Checks the references of INSTALL-WITH-AI.md against the repository, as a pure function over the text: every repository path in a
/// code span, a fenced block or a link exists; every server command (<c>distill-…</c>) is a script, a systemd unit or a command that a
/// setup script installs under /usr/local/sbin; every flag after a known script appears in that script (PowerShell flags as a
/// parameter); every <c>distill-instance</c> subcommand is one its dispatcher knows; and every call of <c>deploy.ps1</c> carries
/// <c>-HideSetupLink</c>, because an AI's output is logged (a call: the script after sudo, bash or pwsh, or with arguments; a bare
/// mention is none). Flags in a command that starts with an external tool (curl, journalctl …) are not checked; a flag in a span
/// without any command must appear in one of the known scripts.
/// </summary>
/// <param name="guide">The text of the guide.</param>
/// <param name="exists">Whether a repository-relative path (forward slashes) is a file or folder.</param>
/// <param name="read">The text of a repository-relative file, or null when it is missing.</param>
internal static partial class InstallGuideReferenceChecker
{
    internal const string HideSetupLinkFlag = "-HideSetupLink";

    private const string DeployScript = "deploy/deploy.ps1";
    private const string InstanceTool = "company-server/distill-instance";
    private const string InstanceCommand = "distill-instance";
    private const string InstalledCommandFolder = "/usr/local/sbin/";

    private static readonly Dictionary<string, string> ScriptSources = new(StringComparer.Ordinal)
    {
        ["deploy.ps1"] = DeployScript,
        ["build-release.sh"] = "deploy/build-release.sh",
        ["server-setup.sh"] = "deploy/server-setup.sh",
        ["fetch-backup.ps1"] = "deploy/fetch-backup.ps1",
        ["distill-setup-link"] = "deploy/distill-setup-link",
        ["distill-reset-owner"] = "deploy/distill-reset-owner",
        ["distill-install-release"] = "deploy/install-release.sh",
        ["distill-backup"] = "deploy/backup.sh",
        ["install-server.sh"] = "company-server/install-server.sh",
        ["distill-instance"] = InstanceTool,
        ["distill-update"] = InstanceTool,
        ["start-distill.ps1"] = "scripts/start-distill.ps1",
    };

    private static readonly string[] CommandFolders = ["deploy", "company-server"];
    private static readonly string[] UnitFolders = ["deploy/systemd", "company-server/systemd"];
    private static readonly string[] InstallingScripts = ["deploy/server-setup.sh", "company-server/install-server.sh"];
    private static readonly string[] UnitSuffixes = [".service", ".timer"];
    private static readonly string[] Wrappers = ["sudo", "bash", "exec", "pwsh", "-File"];

    private static readonly HashSet<string> ExternalTools = new(StringComparer.Ordinal)
    {
        "apt-get", "caddy", "curl", "docker", "git", "gh", "grep", "icacls", "journalctl", "pg_restore", "pwsh", "sha256sum", "shred",
        "ss", "systemctl", "tail", "ufw",
    };

    private static readonly char[] TokenTrim = ['`', '"', '\'', '(', ')', ',', ';', ':', '[', ']'];

    internal static InstallGuideCheckResult Check(string guide, Func<string, bool> exists, Func<string, string?> read)
    {
        var problems = new List<string>();
        var paths = 0;
        var commands = 0;
        var flags = 0;
        var spans = CodeSpans(guide).ToList();

        foreach (var path in spans.SelectMany(RepositoryPathsIn).Concat(LinkTargets(guide)).Distinct(StringComparer.Ordinal))
        {
            paths++;
            if (!exists(path))
            {
                problems.Add($"Path {path} does not exist.");
            }
        }

        foreach (var segment in spans.SelectMany(Segments))
        {
            var tokens = Tokens(segment);
            foreach (var command in tokens.Where(token => CommandName().IsMatch(token)).Distinct(StringComparer.Ordinal))
            {
                commands++;
                if (!CommandExists(command, exists, read))
                {
                    problems.Add($"Command {command} is no script, unit or installed command.");
                }
            }

            flags += CheckFlags(tokens, read, problems);
        }

        return new InstallGuideCheckResult(problems, paths, commands, flags);
    }

    private static int CheckFlags(List<string> tokens, Func<string, string?> read, List<string> problems)
    {
        var checkedFlags = 0;
        string? owner = null;
        var firstIndex = tokens.FindIndex(token => !Wrappers.Contains(token));
        if (firstIndex < 0)
        {
            return checkedFlags;
        }

        var external = ExternalTools.Contains(tokens[firstIndex]);
        for (var index = firstIndex; index < tokens.Count; index++)
        {
            var token = tokens[index];
            var script = ScriptOf(token);
            if (script is not null)
            {
                owner = script;
                if (index != firstIndex)
                {
                    continue;
                }

                if (script == InstanceTool && token.EndsWith(InstanceCommand, StringComparison.Ordinal) && index + 1 < tokens.Count
                    && SubcommandShape().IsMatch(tokens[index + 1]))
                {
                    var subcommand = tokens[index + 1];
                    if (!Regex.IsMatch(read(InstanceTool) ?? string.Empty, $@"(?m)^\s+{Regex.Escape(subcommand)}\)"))
                    {
                        problems.Add($"distill-instance has no subcommand {subcommand}.");
                    }
                }

                var isCall = firstIndex > 0 || tokens.Count > index + 1;
                if (script == DeployScript && isCall && !tokens.Contains(HideSetupLinkFlag, StringComparer.Ordinal))
                {
                    problems.Add("A call of deploy.ps1 lacks -HideSetupLink.");
                }

                continue;
            }

            if (!FlagShape().IsMatch(token) || (owner is null && external))
            {
                continue;
            }

            checkedFlags++;
            var sources = owner is not null ? [owner] : ScriptSources.Values.Distinct(StringComparer.Ordinal).ToArray();
            if (!sources.Any(source => FlagIn(token, read(source))))
            {
                problems.Add($"Flag {token} is not in {(owner ?? "any known script")}.");
            }
        }

        return checkedFlags;
    }

    private static bool FlagIn(string flag, string? source)
    {
        if (source is null)
        {
            return false;
        }

        return flag.StartsWith("--", StringComparison.Ordinal)
            ? source.Contains(flag, StringComparison.Ordinal)
            : Regex.IsMatch(source, $@"\]\${Regex.Escape(flag[1..])}\b", RegexOptions.IgnoreCase);
    }

    private static string? ScriptOf(string rawToken)
    {
        var token = rawToken.Replace('\\', '/');
        token = token.StartsWith("./", StringComparison.Ordinal) ? token[2..] : token.TrimStart('/');
        var name = token[(token.LastIndexOf('/') + 1)..];
        if (!ScriptSources.TryGetValue(name, out var source))
        {
            return null;
        }

        return token == name || token == source || token.EndsWith('/' + source, StringComparison.Ordinal) ? source : null;
    }

    private static bool CommandExists(string command, Func<string, bool> exists, Func<string, string?> read)
    {
        var bare = UnitSuffixes.Aggregate(command, (name, suffix) => name.EndsWith(suffix, StringComparison.Ordinal) ? name[..^suffix.Length] : name);
        return CommandFolders.Any(folder => exists($"{folder}/{command}"))
            || UnitFolders.Any(folder => exists($"{folder}/{command}") || UnitSuffixes.Any(suffix => exists($"{folder}/{bare}{suffix}")))
            || InstallingScripts.Any(script => (read(script) ?? string.Empty).Contains(InstalledCommandFolder + command, StringComparison.Ordinal));
    }

    private static IEnumerable<string> CodeSpans(string guide)
    {
        var withoutFences = FencedBlock().Replace(guide, string.Empty);
        foreach (Match block in FencedBlock().Matches(guide))
        {
            foreach (var line in block.Groups["body"].Value.Split('\n'))
            {
                yield return line;
            }
        }

        foreach (Match span in InlineSpan().Matches(withoutFences))
        {
            yield return span.Groups["body"].Value;
        }
    }

    private static IEnumerable<string> Segments(string span) => CommandSeparator().Split(span).Where(part => part.Trim().Length > 0);

    private static List<string> Tokens(string segment) =>
        segment.Split((char[])[' ', '\t'], StringSplitOptions.RemoveEmptyEntries)
            .Select(token => token.Trim(TokenTrim).TrimEnd('.'))
            .Where(token => token.Length > 0)
            .ToList();

    private static IEnumerable<string> RepositoryPathsIn(string span) =>
        RepositoryPath().Matches(span).Select(match => match.Value.TrimEnd('.', '/'));

    private static IEnumerable<string> LinkTargets(string guide) =>
        MarkdownLink().Matches(guide).Select(match => match.Groups["target"].Value.TrimEnd('/'))
            .Where(target => !target.Contains("://", StringComparison.Ordinal) && !target.StartsWith('#'));

    [GeneratedRegex(@"^```[^\n]*\n(?<body>.*?)^```", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex FencedBlock();

    [GeneratedRegex(@"`(?<body>[^`\n]+)`")]
    private static partial Regex InlineSpan();

    [GeneratedRegex(@"&&|\|\||\||;")]
    private static partial Regex CommandSeparator();

    [GeneratedRegex(@"(?<![\w./-])(?:deploy|company-server|scripts|docs|Klacks\.Distill\.[A-Za-z]+)/[A-Za-z0-9._/-]*")]
    private static partial Regex RepositoryPath();

    [GeneratedRegex(@"\]\((?<target>[^)\s]+)\)")]
    private static partial Regex MarkdownLink();

    [GeneratedRegex(@"^distill-[a-z]+(?:-[a-z]+)*(?:\.service|\.timer)?$")]
    private static partial Regex CommandName();

    [GeneratedRegex(@"^(?:--[a-z][a-z0-9-]*|-[A-Z][A-Za-z]+)$")]
    private static partial Regex FlagShape();

    [GeneratedRegex(@"^[a-z][a-z-]*$")]
    private static partial Regex SubcommandShape();
}
