// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.RegularExpressions;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// No text that Distill ships to a browser or to the model names a script: a server installation has none, and a normal user
/// cannot run one. Covered are the four language files of the web UI, the knowledge nuggets and the setup playbooks.
/// </summary>
[TestFixture]
public partial class ShippedTextsNameNoScriptTests
{
    private static readonly string[] Languages = ["de", "en", "fr", "it"];

    [TestCaseSource(nameof(Languages))]
    public void No_text_of_the_ui_names_a_script(string language)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.UiI18nFile(language)));

        var offenders = document.RootElement.EnumerateObject()
            .Where(entry => entry.Value.ValueKind == JsonValueKind.String && ScriptName().IsMatch(entry.Value.GetString()!))
            .Select(entry => entry.Name)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void No_knowledge_nugget_names_a_script()
    {
        var offenders = RepositoryPaths.KnowledgeFiles()
            .Where(file => ScriptName().IsMatch(File.ReadAllText(file)))
            .Select(Path.GetFileName)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void No_playbook_names_a_script()
    {
        var offenders = RepositoryPaths.PlaybookFiles()
            .Where(file => ScriptName().IsMatch(File.ReadAllText(file)))
            .Select(Path.GetFileName)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [TestCase("Start start-distill.ps1 once", true)]
    [TestCase("run it with -MicrosoftEinrichten", true)]
    [TestCase("the script reset-password in the folder", true)]
    [TestCase("install.sh does it", true)]
    [TestCase("run setup.cmd or setup.bat", true)]
    [TestCase("Open www.sharepoint.com and sign in", false)]
    [TestCase("The cause is in Distill's log", false)]
    public void The_rule_finds_script_names_and_nothing_else(string text, bool expected)
    {
        ScriptName().IsMatch(text).ShouldBe(expected);
    }

    [GeneratedRegex(@"\.(ps1|sh|cmd|bat)\b|start-distill|reset-password|-MicrosoftEinrichten", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ScriptName();
}
