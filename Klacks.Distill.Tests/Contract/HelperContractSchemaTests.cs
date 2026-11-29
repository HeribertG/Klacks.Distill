// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using NJsonSchema;
using Shouldly;

namespace Klacks.Distill.Tests.Contract;

/// <summary>
/// The published helper contract is consistent: every fixture line validates against the schema of its direction, every negative
/// fixture is refused by it, no schema uses the <c>const</c> keyword (the validator ignores it), the fixture set is exactly the
/// documented one, the Distill→helper message types of the schema are exactly <see cref="HelperContract.DistillToHelperTypes"/>
/// (no send verb but <c>unlink</c>), the helper→Distill types exactly <see cref="HelperContract.HelperToDistillTypes"/>, every type
/// appears in a fixture, the id-key vectors are well formed, and the contract document names the version of
/// <see cref="HelperContract"/>.
/// </summary>
[TestFixture]
public class HelperContractSchemaTests
{
    private const string FromDistill = "distill";
    private const string FromHelper = "helper";
    private const string DistillPrefix = "distill.";
    private const string HelperPrefix = "helper.";
    private const string DirectionField = "from";
    private const string MessageField = "msg";
    private const string ConstKeyword = "const";
    private const string EnumKeyword = "enum";
    private const int MinimumLinesPerFixture = 2;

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
    public async Task Every_fixture_line_validates_against_the_schema_of_its_direction()
    {
        var toHelper = await JsonSchema.FromFileAsync(ContractFiles.DistillToHelperSchema);
        var toDistill = await JsonSchema.FromFileAsync(ContractFiles.HelperToDistillSchema);
        var failures = new List<string>();
        var lineCount = 0;
        foreach (var file in ExpectedFixtures)
        {
            var number = 0;
            foreach (var line in File.ReadLines(Path.Combine(ContractFiles.Fixtures, file)))
            {
                number++;
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                lineCount++;
                using var document = JsonDocument.Parse(line);
                var from = document.RootElement.GetProperty(DirectionField).GetString();
                var message = document.RootElement.GetProperty(MessageField).GetRawText();
                var schema = from switch
                {
                    FromDistill => toHelper,
                    FromHelper => toDistill,
                    _ => null,
                };
                if (schema is null)
                {
                    failures.Add($"{file}:{number} has an unknown direction");
                    continue;
                }

                var errors = schema.Validate(message);
                if (errors.Count > 0)
                {
                    failures.Add($"{file}:{number} {string.Join("; ", errors.Select(error => error.Path + " " + error.Kind))}");
                }
            }
        }

        failures.ShouldBeEmpty();
        lineCount.ShouldBeGreaterThanOrEqualTo(ExpectedFixtures.Length * MinimumLinesPerFixture);
    }

    [Test]
    public async Task Every_negative_fixture_is_refused_by_the_schema_of_its_direction()
    {
        var toHelper = await JsonSchema.FromFileAsync(ContractFiles.DistillToHelperSchema);
        var toDistill = await JsonSchema.FromFileAsync(ContractFiles.HelperToDistillSchema);
        foreach (var file in ExpectedInvalid)
        {
            var schema = file.StartsWith(DistillPrefix, StringComparison.Ordinal) ? toHelper
                : file.StartsWith(HelperPrefix, StringComparison.Ordinal) ? toDistill
                : throw new InvalidOperationException($"{file} names no direction");
            schema.Validate(await File.ReadAllTextAsync(Path.Combine(ContractFiles.Invalid, file)))
                .ShouldNotBeEmpty($"{file} must be refused");
        }
    }

    [Test]
    public void No_schema_uses_the_const_keyword_because_the_validator_ignores_it()
    {
        var offenders = new[] { ContractFiles.DistillToHelperSchema, ContractFiles.HelperToDistillSchema }
            .Where(path =>
            {
                using var document = JsonDocument.Parse(File.ReadAllText(path));
                return ContainsKey(document.RootElement, ConstKeyword);
            })
            .Select(Path.GetFileName);

        offenders.ShouldBeEmpty();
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
            .Select(line => JsonDocument.Parse(line).RootElement.GetProperty(MessageField).GetProperty(HelperContract.TypeField).GetString())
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

    private static bool ContainsKey(JsonElement element, string key)
    {
        return element.ValueKind switch
        {
            JsonValueKind.Object => element.EnumerateObject()
                .Any(property => property.NameEquals(key) || ContainsKey(property.Value, key)),
            JsonValueKind.Array => element.EnumerateArray().Any(item => ContainsKey(item, key)),
            _ => false,
        };
    }

    private static List<string> TypesOf(string schemaPath)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(schemaPath));
        return document.RootElement.GetProperty("definitions").EnumerateObject()
            .Where(definition => definition.Value.TryGetProperty("properties", out var properties)
                && properties.TryGetProperty(HelperContract.TypeField, out var type) && type.TryGetProperty(EnumKeyword, out _))
            .Select(definition => definition.Value.GetProperty("properties").GetProperty(HelperContract.TypeField)
                .GetProperty(EnumKeyword).EnumerateArray().Single().GetString()!)
            .ToList();
    }
}
