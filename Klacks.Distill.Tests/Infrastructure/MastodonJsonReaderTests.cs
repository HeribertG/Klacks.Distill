// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Infrastructure.Mastodon;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The reader of members of an untrusted JSON answer never throws: a member that is missing, has another JSON type or holds bytes that
/// are not valid UTF-8 reads as absent.
/// </summary>
[TestFixture]
public class MastodonJsonReaderTests
{
    private const string Name = "name";
    private const byte InvalidByte = 0xFF;

    [Test]
    public void A_string_member_reads_its_text()
    {
        using var document = JsonDocument.Parse("{\"name\":\"value\"}");

        MastodonJsonReader.ReadString(document.RootElement, Name).ShouldBe("value");
    }

    [TestCase("{\"name\":1}")]
    [TestCase("{\"other\":\"value\"}")]
    [TestCase("[]")]
    public void A_missing_or_differently_typed_member_reads_as_null(string json)
    {
        using var document = JsonDocument.Parse(json);

        MastodonJsonReader.ReadString(document.RootElement, Name).ShouldBeNull();
    }

    [Test]
    public void A_string_with_invalid_utf8_reads_as_null_and_never_throws()
    {
        var bytes = Encoding.UTF8.GetBytes("{\"name\":\"#bc\"}");
        bytes[Array.IndexOf(bytes, (byte)'#')] = InvalidByte;
        using var document = JsonDocument.Parse(bytes);

        Should.NotThrow(() => MastodonJsonReader.ReadString(document.RootElement, Name)).ShouldBeNull();
    }
}
