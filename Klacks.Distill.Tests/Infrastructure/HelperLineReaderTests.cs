// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Klacks.Distill.Tests.LinkedDevices;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class HelperLineReaderTests
{
    [Test]
    public async Task Lines_are_read_one_by_one_also_when_they_arrive_byte_by_byte()
    {
        var reader = new HelperLineReader(new TrickleStream(Encoding.UTF8.GetBytes("{\"t\":\"bye\"}\n{\"t\":\"hello\"}\n"), 1));

        (await reader.ReadLineAsync(CancellationToken.None)).ShouldBe(HelperLineRead.Of("{\"t\":\"bye\"}"));
        (await reader.ReadLineAsync(CancellationToken.None)).ShouldBe(HelperLineRead.Of("{\"t\":\"hello\"}"));
        (await reader.ReadLineAsync(CancellationToken.None)).Kind.ShouldBe(HelperLineReadKind.End);
    }

    [Test]
    public async Task A_half_line_before_stdout_closes_is_discarded()
    {
        var reader = new HelperLineReader(new TrickleStream(Encoding.UTF8.GetBytes("{\"t\":\"bye\"}\n{\"t\":\"mess"), 4));

        (await reader.ReadLineAsync(CancellationToken.None)).Kind.ShouldBe(HelperLineReadKind.Line);
        (await reader.ReadLineAsync(CancellationToken.None)).ShouldBe(HelperLineRead.EndOfStream);
    }

    [Test]
    public async Task A_line_of_exactly_the_limit_including_its_line_end_is_read()
    {
        var content = new string('a', HelperContract.MaxLineBytes - 1);
        var reader = new HelperLineReader(new TrickleStream(Encoding.UTF8.GetBytes(content + "\n"), 4096));

        (await reader.ReadLineAsync(CancellationToken.None)).Text.ShouldBe(content);
    }

    [Test]
    public async Task A_line_over_the_limit_is_refused_without_buffering_it()
    {
        var stream = new TrickleStream([], 4096, (byte)'a');
        var reader = new HelperLineReader(stream);

        (await reader.ReadLineAsync(CancellationToken.None)).Kind.ShouldBe(HelperLineReadKind.TooLong);
        stream.BytesHandedOut.ShouldBeLessThanOrEqualTo(HelperContract.MaxLineBytes + 4096);
    }

    [Test]
    public async Task A_line_that_is_not_utf8_is_refused()
    {
        var reader = new HelperLineReader(new TrickleStream([0x7B, 0xC3, 0x28, 0x7D, 0x0A], 16));

        (await reader.ReadLineAsync(CancellationToken.None)).Kind.ShouldBe(HelperLineReadKind.NotUtf8);
    }

    [Test]
    public void The_string_form_of_a_read_line_shows_its_length_only()
    {
        HelperLineRead.Of("{\"previewSource\":\"secret words\"}").ToString().ShouldNotContain("secret words");
    }
}
