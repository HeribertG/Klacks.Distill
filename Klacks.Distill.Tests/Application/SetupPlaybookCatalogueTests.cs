// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Domain.Enums;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The strict reading of one playbook file: a complete file is read, and every broken shape (an unknown member, a missing one, a null
/// text, a missing language, an unknown enum name, a number in place of an enum name) is refused with the name of the file.
/// </summary>
[TestFixture]
public class SetupPlaybookCatalogueTests
{
    private const string FileName = "sample.json";
    private const string Pickable = "\"pickable\": false,";
    private const string Name = "\"name\": { \"de\": \"Probe\", \"en\": \"Sample\", \"fr\": \"Essai\", \"it\": \"Prova\" },";
    private const string Kind = "\"kind\": \"Slack\",";
    private const string DoneOn = "\"doneOn\": \"ConnectionVerified\",";

    private const string Complete = """
        {
          "key": "sample",
          "kind": "Slack",
          "provider": null,
          "providerNames": [],
          "domains": [],
          "pickable": false,
          "name": { "de": "Probe", "en": "Sample", "fr": "Essai", "it": "Prova" },
          "prepare": [],
          "steps": [
            {
              "id": "connect",
              "doneOn": "ConnectionVerified",
              "title": { "de": "a", "en": "a", "fr": "a", "it": "a" },
              "text": { "de": "b", "en": "b", "fr": "b", "it": "b" },
              "why": { "de": "c", "en": "c", "fr": "c", "it": "c" }
            }
          ],
          "stumbles": [],
          "facts": []
        }
        """;

    [Test]
    public void A_complete_file_is_read()
    {
        var playbook = Read(Complete);

        playbook.Key.ShouldBe("sample");
        playbook.Kind.ShouldBe(SourceKind.Slack);
        playbook.Name.En.ShouldBe("Sample");
        playbook.Steps.Single().DoneOn.ShouldBe(SetupSignalKind.ConnectionVerified);
    }

    [TestCase(Pickable, "\"pickable\": false, \"colour\": \"red\",", TestName = "An_unknown_member_is_refused")]
    [TestCase(Pickable, "", TestName = "A_missing_member_is_refused")]
    [TestCase(Name, "\"name\": null,", TestName = "A_null_text_is_refused")]
    [TestCase(Name, "\"name\": { \"de\": \"Probe\", \"en\": \"Sample\", \"fr\": \"Essai\" },", TestName = "A_text_without_one_language_is_refused")]
    [TestCase(Kind, "\"kind\": \"Fax\",", TestName = "An_unknown_source_kind_is_refused")]
    [TestCase(Kind, "\"kind\": 3,", TestName = "A_number_in_place_of_the_source_kind_is_refused")]
    [TestCase(DoneOn, "\"doneOn\": 9,", TestName = "A_number_in_place_of_the_signal_is_refused")]
    public void A_broken_file_is_refused_with_its_name(string part, string broken)
    {
        Complete.ShouldContain(part);

        var failure = Should.Throw<InvalidOperationException>(() => Read(Complete.Replace(part, broken, StringComparison.Ordinal)));

        failure.Message.ShouldContain(FileName);
    }

    private static SetupPlaybook Read(string json)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        return SetupPlaybookCatalogue.Read(stream, FileName);
    }
}
