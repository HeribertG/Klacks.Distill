// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Klacks.Distill.Tests.Contract;
using Klacks.Distill.Tests.LinkedDevices;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The parser accepts every helper line of the published fixtures with its typed reader, refuses every negative helper fixture, and
/// reports a refusal by code and field only, never by a value.
/// </summary>
[TestFixture]
public class HelperLineParserTests
{
    [Test]
    public void Every_helper_line_of_every_fixture_parses_with_its_typed_reader()
    {
        var failures = new List<string>();
        foreach (var file in Directory.EnumerateFiles(ContractFiles.Fixtures, "*.jsonl"))
        {
            foreach (var raw in File.ReadLines(file).Where(line => !string.IsNullOrWhiteSpace(line)))
            {
                using var document = JsonDocument.Parse(raw);
                if (document.RootElement.GetProperty("from").GetString() != "helper")
                {
                    continue;
                }

                var text = document.RootElement.GetProperty("msg").GetRawText();
                var parsed = HelperLineParser.Parse(text, out var line);
                var typed = parsed is null ? ReadTyped(line!) : parsed;
                if (typed is not null)
                {
                    failures.Add($"{Path.GetFileName(file)}: {typed.Code}/{typed.Field}");
                }
            }
        }

        failures.ShouldBeEmpty();
    }

    [TestCase("helper.unknown-type.json", HelperFaultCodes.UnknownType)]
    [TestCase("helper.hello-bad-contract.json", HelperFaultCodes.BadField)]
    [TestCase("helper.state-unknown.json", HelperFaultCodes.BadField)]
    [TestCase("helper.message-missing-seq.json", HelperFaultCodes.MissingField)]
    [TestCase("helper.message-bad-external-id.json", HelperFaultCodes.BadField)]
    [TestCase("helper.message-context-group.json", HelperFaultCodes.BadField)]
    public void Every_negative_helper_fixture_is_refused_with_its_code(string file, string code)
    {
        var text = File.ReadAllText(Path.Combine(ContractFiles.Invalid, file));

        var fault = HelperLineParser.Parse(text, out var line) ?? ReadTyped(line!);

        fault.ShouldNotBeNull();
        fault.Code.ShouldBe(code);
    }

    [TestCase("not json", HelperFaultCodes.NotJson)]
    [TestCase("[1,2]", HelperFaultCodes.NotJson)]
    [TestCase("{\"x\":1}", HelperFaultCodes.MissingField)]
    [TestCase("{\"t\":5}", HelperFaultCodes.BadField)]
    public void A_line_without_a_readable_type_is_refused(string text, string code)
    {
        HelperLineParser.Parse(text, out _)!.Code.ShouldBe(code);
    }

    [Test]
    public void A_message_with_a_bad_field_but_a_readable_seq_reports_the_seq()
    {
        var text = File.ReadAllText(Path.Combine(ContractFiles.Invalid, "helper.message-context-group.json"));
        HelperLineParser.Parse(text, out var line).ShouldBeNull();

        var fault = HelperLineParser.TryReadMessage(line!, out var message, out var seq);

        (fault!.Code, fault.Field, seq, message).ShouldBe((HelperFaultCodes.BadField, "context", 1L, null));
    }

    [Test]
    public void A_message_parses_into_the_domain_shape_with_its_label_and_a_clamped_time()
    {
        var text = "{\"t\":\"message\",\"seq\":7,\"externalId\":\"" + LinkedDeviceTestData.AnnaKey + ":3EB0\",\"chat\":{\"key\":\""
            + LinkedDeviceTestData.AnnaKey + "\",\"kind\":\"direct\",\"label\":\"Anna\"},\"sender\":{\"key\":\"" + LinkedDeviceTestData.AnnaKey
            + "\",\"name\":\"Anna\",\"nameSource\":\"contact\",\"isBot\":true},\"context\":\"directMessage\",\"sentUtc\":\"2026-11-30T08:00:00Z\","
            + "\"serverUtc\":\"2026-11-28T08:00:00Z\",\"flags\":{\"disappearing\":false,\"viewOnce\":true,\"restricted\":false,\"fromMe\":false},"
            + "\"contentKind\":\"photo\",\"unknownField\":1}";
        HelperLineParser.Parse(text, out var line).ShouldBeNull();

        HelperLineParser.TryReadMessage(line!, out var message, out var seq).ShouldBeNull();

        seq.ShouldBe(7);
        (message!.ChatIsGroup, message.SenderIsBot, message.ViewOnce, message.ContentLabel, message.PreviewText, message.Context)
            .ShouldBe((false, true, true, NotifyPreviewLabels.Photo, null, ChatContext.DirectMessage));
        message.ReceivedUtc.ShouldBe(new DateTime(2026, 11, 28, 8, 0, 0, DateTimeKind.Utc));
        message.ReceivedUtc.Kind.ShouldBe(DateTimeKind.Utc);
    }

    [TestCase("2026-11-28T08:00:00+01:00")]
    [TestCase("2026-11-28 08:00:00")]
    [TestCase("2026-11-28T08:00:00")]
    public void A_time_that_is_not_utc_with_z_is_refused(string value)
    {
        var text = "{\"t\":\"heartbeat\",\"connected\":true,\"lastServerTrafficUtc\":\"" + value + "\"}";
        HelperLineParser.Parse(text, out var line).ShouldBeNull();

        HelperLineParser.TryReadHeartbeat(line!, out _, out _)!.Field.ShouldBe("lastServerTrafficUtc");
    }

    [Test]
    public void A_fault_never_carries_a_value_of_the_line()
    {
        var text = "{\"t\":\"message\",\"seq\":1,\"externalId\":\"4915112345678@s.whatsapp.net:1\"}";
        HelperLineParser.Parse(text, out var line).ShouldBeNull();

        var fault = HelperLineParser.TryReadMessage(line!, out _, out _);

        fault!.ToString().ShouldNotContain("4915112345678");
        fault.Field.ShouldBe("externalId");
    }

    [Test]
    public void The_link_data_is_hidden_from_the_string_form()
    {
        HelperLineParser.Parse("{\"t\":\"linkStep\",\"display\":\"qr\",\"data\":\"qr-secret-1\",\"expiresUtc\":\"2026-11-28T08:00:00Z\"}", out var line);

        HelperLineParser.TryReadLinkStep(line!, out var step).ShouldBeNull();
        step!.LinkData.ShouldBe("qr-secret-1");
        step.ToString().ShouldNotContain("qr-secret-1");
    }

    [Test]
    public void The_string_form_of_a_parsed_line_shows_its_type_only()
    {
        HelperLineParser.Parse("{\"t\":\"revoked\",\"externalId\":\"secret-id-77\"}", out var line).ShouldBeNull();

        line!.ToString().ShouldNotContain("secret-id-77");
        line.ToString().ShouldContain(HelperContract.Revoked);
    }

    private static HelperLineFault? ReadTyped(HelperLine line) => line.Type switch
    {
        HelperContract.Hello => HelperLineParser.TryReadHello(line, out _),
        HelperContract.State => HelperLineParser.TryReadState(line, out _),
        HelperContract.LinkStep => HelperLineParser.TryReadLinkStep(line, out _),
        HelperContract.Linked => HelperLineParser.TryReadLinked(line, out _),
        HelperContract.LinkFailed => HelperLineParser.TryReadLinkFailed(line, out _),
        HelperContract.Message => HelperLineParser.TryReadMessage(line, out _, out _),
        HelperContract.Revoked => HelperLineParser.TryReadRevoked(line, out _),
        HelperContract.Drained => HelperLineParser.TryReadDrained(line, out _, out _),
        HelperContract.Heartbeat => HelperLineParser.TryReadHeartbeat(line, out _, out _),
        HelperContract.Unlinked => HelperLineParser.TryReadUnlinked(line, out _),
        HelperContract.Error => HelperLineParser.TryReadError(line, out _),
        HelperContract.Bye => null,
        _ => new HelperLineFault(HelperFaultCodes.UnknownType, HelperContract.TypeField),
    };
}
