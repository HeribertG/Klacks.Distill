// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Klacks.Distill.Tests.Contract;
using Klacks.Distill.Tests.LinkedDevices;
using NJsonSchema;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Every command Distill writes validates against the published Distill-to-helper schema, ends with one line feed, and concurrent
/// writers never interleave their lines.
/// </summary>
[TestFixture]
public class HelperCommandWriterTests
{
    [Test]
    public async Task Every_command_validates_against_the_published_schema()
    {
        var schema = await JsonSchema.FromFileAsync(ContractFiles.DistillToHelperSchema);
        var output = new MemoryStream();
        var writer = new HelperCommandWriter(output);

        await writer.StartAsync("/data/store.db", LinkedDeviceTestData.TestKey, LinkedDeviceTestData.TestKey, "Klacks Distill (read-only)", true, CancellationToken.None);
        await writer.LinkAsync(HelperContract.MethodCode, "+41790000042", CancellationToken.None);
        await writer.LinkAsync(HelperContract.MethodQr, null, CancellationToken.None);
        await writer.CancelLinkAsync(CancellationToken.None);
        await writer.ConnectDrainAsync(90, CancellationToken.None);
        await writer.ConnectStayAsync(CancellationToken.None);
        await writer.DisconnectAsync(CancellationToken.None);
        await writer.AckAsync(3, CancellationToken.None);
        await writer.NackAsync(4, HelperNackReason.AccountGone, CancellationToken.None);
        await writer.ConfigureAsync(false, CancellationToken.None);
        await writer.StatusAsync(CancellationToken.None);
        await writer.UnlinkAsync(CancellationToken.None);
        await writer.ShutdownAsync(CancellationToken.None);

        var text = Encoding.UTF8.GetString(output.ToArray());
        text.ShouldEndWith("\n");
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        lines.Length.ShouldBe(13);
        foreach (var line in lines)
        {
            schema.Validate(line).ShouldBeEmpty(line.Length.ToString());
        }

        lines[0].ShouldContain(LinkedDeviceTestData.TestKeyBase64);
        lines[8].ShouldContain("\"reason\":\"accountGone\"");
    }

    [Test]
    public async Task The_start_line_is_built_in_one_buffer_of_the_line_limit_that_holds_only_zeros_after_the_write()
    {
        var output = new CapturingWriteStream();
        var writer = new HelperCommandWriter(output);
        var longStorePath = "/data/" + new string('s', 2000) + "/store.db";

        await writer.StartAsync(longStorePath, LinkedDeviceTestData.TestKey, LinkedDeviceTestData.TestKey, "Klacks Distill (read-only)", true, CancellationToken.None);
        await writer.AckAsync(1, CancellationToken.None);

        output.Arrays.Count.ShouldBe(2);
        output.Arrays.ShouldAllBe(array => array.Length == HelperContract.MaxLineBytes);
        output.Arrays.ShouldAllBe(array => array.All(value => value == 0));
    }

    [Test]
    public async Task A_sequence_number_below_one_is_refused()
    {
        var writer = new HelperCommandWriter(new MemoryStream());

        await Should.ThrowAsync<ArgumentOutOfRangeException>(() => writer.AckAsync(0, CancellationToken.None));
        await Should.ThrowAsync<ArgumentOutOfRangeException>(() => writer.NackAsync(-1, HelperNackReason.Invalid, CancellationToken.None));
    }

    [Test]
    public async Task Concurrent_writers_never_interleave_their_lines()
    {
        var output = new MemoryStream();
        var writer = new HelperCommandWriter(output);

        await Task.WhenAll(Enumerable.Range(1, 200).Select(seq => writer.AckAsync(seq, CancellationToken.None)));

        var lines = Encoding.UTF8.GetString(output.ToArray()).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        lines.Length.ShouldBe(200);
        lines.ShouldAllBe(line => line.StartsWith("{\"t\":\"ack\",\"seq\":", StringComparison.Ordinal) && line.EndsWith('}'));
    }

    [Test]
    public async Task Concurrent_writers_never_interleave_their_lines_on_a_slow_pipe()
    {
        var output = new YieldingWriteStream();
        var writer = new HelperCommandWriter(output);

        await Task.WhenAll(Enumerable.Range(1, 50).Select(seq => Task.Run(() => writer.AckAsync(seq, CancellationToken.None))));

        var lines = Encoding.UTF8.GetString(output.ToArray()).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        lines.Length.ShouldBe(50);
        lines.Select(line => line.Replace("{\"t\":\"ack\",\"seq\":", string.Empty, StringComparison.Ordinal).TrimEnd('}'))
            .Select(int.Parse).Order().ShouldBe(Enumerable.Range(1, 50));
    }

    [Test]
    public async Task A_write_into_a_closed_pipe_throws_an_io_exception()
    {
        var output = new MemoryStream();
        var writer = new HelperCommandWriter(output);
        output.Dispose();

        await Should.ThrowAsync<IOException>(() => writer.AckAsync(1, CancellationToken.None));
    }
}
