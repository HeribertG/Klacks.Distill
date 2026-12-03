// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// The source-text checks shared by the read-only client guards (<see cref="ReadOnlyClientGuardTests"/> and the provider-specific
/// guards such as <see cref="MastodonReadOnlyGuardTests"/>). Every check works on a text, so each guard can prove it with a bad sample.
/// </summary>
internal static partial class ReadOnlyClientGuardRules
{
    internal const string NetworkFolder = "Infrastructure/Network/";
    internal const string SetupFile = "NetworkHttpClientSetup.cs";
    internal const string ProgramFile = "Program.cs";
    internal const string BuildUriMethod = "BuildUri";
    internal const string CustomMethodName = "CUSTOM";

    internal static readonly string[] AllowedLogPlaceholders = ["AccountId", "Route", "Kind", "ExceptionType", "Result", "Count"];

    internal static readonly string[] ContentIdentifiers =
    [
        "host", "key", "nonce", "userName", "title", "raw", "text", "body", "postId", "notificationId", "deviceCode", "userCode", "clientId",
        "address", "uri", "url", "name", "displayName", "forum", "token", "code", "payload",
    ];

    internal static readonly string[] MethodPolicingFiles =
        [NetworkFolder + "ReadOnlyHttpAllowList.cs", NetworkFolder + "ReadOnlyRequestGuardHandler.cs"];

    internal static bool IsMethodPolicingFile(string path) =>
        MethodPolicingFiles.Contains(RepositoryPaths.Relative(path).Replace('\\', '/'), StringComparer.Ordinal);

    internal static IEnumerable<string> FilesOf(ReadOnlyClientGuardCase guardCase) =>
        RepositoryPaths.ApiSourceFiles().Where(path =>
        {
            var relative = RepositoryPaths.Relative(path).Replace('\\', '/');
            return !(guardCase.ExcludedFolders ?? []).Any(folder => relative.StartsWith(folder, StringComparison.Ordinal))
                && (relative.StartsWith(guardCase.Folder, StringComparison.Ordinal)
                    || relative.StartsWith(NetworkFolder, StringComparison.Ordinal)
                    || Path.GetFileName(path).Contains(guardCase.Marker, StringComparison.Ordinal));
        });

    internal static bool IsInfrastructureFile(ReadOnlyClientGuardCase guardCase, string path)
    {
        var relative = RepositoryPaths.Relative(path).Replace('\\', '/');
        return relative.StartsWith(guardCase.Folder, StringComparison.Ordinal) || relative.StartsWith(NetworkFolder, StringComparison.Ordinal);
    }

    internal static string PathOf(ReadOnlyClientGuardCase guardCase, string fileName) =>
        FilesOf(guardCase).Single(path => string.Equals(Path.GetFileName(path), fileName, StringComparison.Ordinal));

    internal static string StripComments(string source) =>
        string.Join('\n', source.Split('\n').Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal)));

    internal static bool UsesNamedHttpClient(string source, string httpClientNameConstant)
    {
        var parts = httpClientNameConstant.Split('.');
        var owner = Regex.Escape(parts[0]);
        var member = Regex.Escape(parts[1]);
        return Regex.IsMatch(source, $@"\b{owner}\s*\.\s*{member}\b|\busing\s+static\s+[\w.]*\b{owner}\s*;");
    }

    internal static bool UsesNonGetMethod(string source) => NonGetMember().IsMatch(source);

    internal static IReadOnlyList<string> MethodsOutside(string source, IReadOnlyList<string> allowed)
    {
        var code = StripComments(source);
        var used = NamedMethod().Matches(code).Select(match => match.Groups["method"].Value.ToUpperInvariant())
            .Concat(MethodHelper().Matches(code).Select(match => match.Groups["method"].Value.ToUpperInvariant()))
            .Concat(GetHelper().Matches(code).Select(_ => "GET"))
            .Concat(CustomMethod().Matches(code).Select(_ => CustomMethodName));
        return used.Where(method => !allowed.Contains(method, StringComparer.Ordinal)).Distinct().ToList();
    }

    internal static bool UsesUrlFromAnswer(string source) => AnswerUrlUse().IsMatch(source);

    internal static int CountRequestMessages(string source) => RequestMessage().Matches(StripComments(source)).Count;

    internal static IReadOnlyList<string> LiteralsOutsideAllowList(string source, IReadOnlyList<string> templates, bool inInfrastructure = true) =>
        StripComments(source).Split('\n')
            .SelectMany(line => StringLiteral().Matches(line).Select(match => match.Groups["text"].Value))
            .Where(text => (PathMarker().IsMatch(text) || (inInfrastructure && ApiPathMarker().IsMatch(text)))
                && !templates.Contains(text, StringComparer.Ordinal))
            .ToList();

    internal static IReadOnlyList<string> UriConstructionOutside(string source, string allowedMethod) =>
        LinesWithMethod(source)
            .Where(entry => entry.Method != allowedMethod && UriConstruction().IsMatch(entry.Line))
            .Select(entry => entry.Line.Trim())
            .ToList();

    internal static IReadOnlyList<string> CallersOf(string source, string method) =>
        LinesWithMethod(StripComments(source))
            .Where(entry => entry.Method != method && Regex.IsMatch(entry.Line, @"(?<![.\w])" + method + @"\("))
            .Select(entry => entry.Method)
            .Distinct()
            .ToList();

    internal static IEnumerable<(string Method, string Line)> LinesWithMethod(string source)
    {
        var method = string.Empty;
        foreach (var line in source.Split('\n'))
        {
            var declaration = MemberDeclaration().Match(line);
            if (declaration.Success)
            {
                method = declaration.Groups["name"].Value;
            }

            yield return (method, line);
        }
    }

    internal static IReadOnlyList<string> LogViolations(string source, IReadOnlyList<string>? extraPlaceholders = null)
    {
        var allowed = AllowedLogPlaceholders.Concat(extraPlaceholders ?? []).ToList();
        var violations = new List<string>();
        foreach (Match call in LogCall().Matches(StripComments(source)))
        {
            var arguments = call.Groups["args"].Value.Trim();
            if (!arguments.StartsWith('"'))
            {
                violations.Add("non-literal template");
                continue;
            }

            violations.AddRange(Placeholder().Matches(arguments)
                .Select(match => match.Groups["name"].Value)
                .Where(name => !allowed.Contains(name, StringComparer.Ordinal))
                .Select(name => $"{{{name}}}"));
            if (ForbiddenLogArgument().IsMatch(arguments))
            {
                violations.Add(".Message or ToString in a log argument");
            }
        }

        return violations;
    }

    internal static IReadOnlyList<string> LogArgumentsNamingContent(string source, IReadOnlyList<string>? extraIdentifiers = null)
    {
        var offenders = new List<string>();
        var forbidden = ContentIdentifiers.Concat(extraIdentifiers ?? []).ToList();
        foreach (Match call in LogCall().Matches(StripComments(source)))
        {
            var arguments = TypeNameOfException().Replace(StringLiteral().Replace(call.Groups["args"].Value, string.Empty), string.Empty);
            offenders.AddRange(Identifier().Matches(arguments)
                .Select(match => match.Value)
                .Where(name => forbidden.Contains(name, StringComparer.OrdinalIgnoreCase)));
        }

        return offenders;
    }

    [GeneratedRegex("\"(?<text>(?:[^\"\\\\]|\\\\.)*)\"")]
    private static partial Regex StringLiteral();

    [GeneratedRegex(@"[A-Za-z_]\w*")]
    private static partial Regex Identifier();

    [GeneratedRegex(@"\.\s*GetType\s*\(\s*\)\s*\.\s*Name\b")]
    private static partial Regex TypeNameOfException();

    [GeneratedRegex(@"(?:^|/)v\d+/|oauth/", RegexOptions.IgnoreCase)]
    private static partial Regex PathMarker();

    [GeneratedRegex(@"^/?api/", RegexOptions.IgnoreCase)]
    private static partial Regex ApiPathMarker();

    [GeneratedRegex(@"HttpMethod\s*\.\s*(?<method>Get|Post|Put|Delete|Patch|Head|Options|Trace|Connect)\b")]
    private static partial Regex NamedMethod();

    [GeneratedRegex(@"\b(?<method>Post|Put|Patch|Delete)(?:AsJson)?Async\b")]
    private static partial Regex MethodHelper();

    [GeneratedRegex(@"\bGet(?:String|Stream|ByteArray|FromJson)Async\b")]
    private static partial Regex GetHelper();

    [GeneratedRegex(@"new\s+HttpMethod\s*\(")]
    private static partial Regex CustomMethod();

    [GeneratedRegex(@"HttpMethod\s*\.\s*(?:Post|Put|Delete|Patch|Head|Options|Trace|Connect)\b|new\s+HttpMethod\s*\(|\b(?:Post|Put|Patch|Delete)(?:AsJson)?Async\b")]
    private static partial Regex NonGetMember();

    [GeneratedRegex(@"new\s+HttpRequestMessage\s*\(")]
    private static partial Regex RequestMessage();

    [GeneratedRegex("\"Link\"|\\.Link\\b|Headers\\s*\\.\\s*Location\\b|\\bRequestUri\\s*=")]
    private static partial Regex AnswerUrlUse();

    [GeneratedRegex(@"\bnew\s+Uri\s*\(|\bUriBuilder\b")]
    private static partial Regex UriConstruction();

    [GeneratedRegex(@"^    (?:public|private|internal|protected)\s[^=;(]*?\b(?<name>\w+)\s*(?:<[^>]*>)?\(")]
    private static partial Regex MemberDeclaration();

    [GeneratedRegex(@"\b\w*[lL]ogger\s*\.\s*Log(?:Trace|Debug|Information|Warning|Error|Critical)\s*\((?<args>[^;]*?)\)\s*;", RegexOptions.Singleline)]
    private static partial Regex LogCall();

    [GeneratedRegex(@"\{(?<name>\w+)(?:[:,][^}]*)?\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"\.Message\b|\.ToString\s*\(|\.StackTrace\b")]
    private static partial Regex ForbiddenLogArgument();
}
