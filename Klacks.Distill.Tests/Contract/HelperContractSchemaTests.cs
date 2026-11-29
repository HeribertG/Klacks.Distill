// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Shouldly;

namespace Klacks.Distill.Tests.Contract;

/// <summary>
/// The published helper contract is consistent: the fixture set is exactly the documented one, the Distill→helper message types
/// of the schema are exactly <see cref="HelperContract.DistillToHelperTypes"/> (no send verb but <c>unlink</c>), the helper→Distill
/// types exactly <see cref="HelperContract.HelperToDistillTypes"/>, every type appears in a fixture, the id-key vectors are well
/// formed, and the contract document names the version of <see cref="HelperContract"/>.
/// </summary>
[TestFixture]
public class HelperContractSchemaTests
{
    private static readonly string[] ExpectedFixtures =
    [
        "disappearing-with-preview.jsonl", "drain-three-messages.jsonl", "duplicate-redelivery.jsonl", "from-me-nacked.jsonl",
        "keys-in-use.jsonl", "link-expired.jsonl", "link-qr-refresh.jsonl", "link-success.jsonl", "logged-out.jsonl",
        "nack-and-redelivery.jsonl", "outdated.jsonl", "revoked.jsonl", "signal-stay-heartbeat.jsonl", "start-and-idle.jsonl",
        "temp-banned.jsonl", "unlink-confirmed.jsonl", "unlink-failed.jsonl",
    ];

    private static readonly string[] ExpectedInvalid =
    [
        "distill.mark-read.json", "distill.send-verb.json", "distill.start-short-key.json", "helper.hello-bad-contract.json",
        "helper.message-bad-external-id.json", "helper.message-context-group.json", "helper.message-missing-seq.json",
        "helper.state-unknown.json", "helper.unknown-type.json",
    ];

    private static readonly string[] SendLikeWords =
        ["send", "mark", "read", "react", "presence", "typing", "join", "leave", "post", "reply", "forward", "delete", "edit"];

    [Test]
    public void The_fixture_set_is_exactly_the_documented_one()
    {
        Directory.EnumerateFiles(ContractFiles.Fixtures).Select(Path.GetFileName).Order(StringComparer.Ordinal)
            .ShouldBe(ExpectedFixtures);
        Directory.EnumerateFiles(ContractFiles.Invalid).Select(Path.GetFileName).Order(StringComparer.Ordinal)
            .ShouldBe(ExpectedInvalid);
    }

    [Test]
    public void The_distill_to_helper_types_are_exactly_the_contract_list_and_only_unlink_writes_to_the_network()
    {
        TypesOf(ContractFiles.DistillToHelperSchema).ShouldBe(HelperContract.DistillToHelperTypes, ignoreOrder: true);
        HelperContract.DistillToHelperTypes.ShouldBe(
            ["start", "link", "cancelLink", "connect", "disconnect", "ack", "nack", "configure", "status", "unlink", "shutdown"],
            ignoreOrder: true);
        HelperContract.DistillToHelperTypes
            .Where(type => SendLikeWords.Any(word => type.Contains(word, StringComparison.OrdinalIgnoreCase)))
            .ShouldBeEmpty();
    }

    [Test]
    public void The_helper_to_distill_types_are_exactly_the_contract_list()
    {
        TypesOf(ContractFiles.HelperToDistillSchema).ShouldBe(HelperContract.HelperToDistillTypes, ignoreOrder: true);
    }

    [Test]
    public void Every_type_of_the_schemas_appears_in_at_least_one_fixture()
    {
        var seen = ExpectedFixtures
            .SelectMany(file => File.ReadLines(Path.Combine(ContractFiles.Fixtures, file)))
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Select(line => JsonDocument.Parse(line).RootElement.GetProperty("msg").GetProperty("t").GetString())
            .ToHashSet(StringComparer.Ordinal);

        HelperContract.DistillToHelperTypes.Concat(HelperContract.HelperToDistillTypes).Where(type => !seen.Contains(type))
            .ShouldBeEmpty();
    }

    [Test]
    public void The_contract_document_names_the_version_of_the_code()
    {
        File.ReadAllText(ContractFiles.ContractDocument)
            .ShouldContain($"Contract version: **{HelperContract.Major}.{HelperContract.Minor}**");
    }

    [Test]
    public void The_id_key_vectors_are_well_formed()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(ContractFiles.IdKeyVectors));
        Convert.FromBase64String(document.RootElement.GetProperty("idKey").GetString()!).Length.ShouldBe(32);
        var vectors = document.RootElement.GetProperty("vectors").EnumerateArray().ToList();
        vectors.Count.ShouldBe(5);
        vectors.ShouldAllBe(vector => vector.GetProperty("key").GetString()!.Length == 26);
    }

    private static List<string> TypesOf(string schemaPath)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(schemaPath));
        return document.RootElement.GetProperty("definitions").EnumerateObject()
            .Where(definition => definition.Value.TryGetProperty("properties", out var properties)
                && properties.TryGetProperty("t", out var type) && type.TryGetProperty("const", out _))
            .Select(definition => definition.Value.GetProperty("properties").GetProperty("t").GetProperty("const").GetString()!)
            .ToList();
    }
}
