// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Klacks.Distill.Tests.LinkedDevices;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class HelperStderrSinkTests
{
    private static readonly Guid Account = Guid.NewGuid();

    [Test]
    public async Task A_listed_code_is_logged_with_the_account_and_never_any_other_text()
    {
        var logs = new LogCapture();
        var text = "{\"level\":\"warning\",\"code\":\"libraryWarning\",\"n\":3}\n" +
                   "{\"level\":\"error\",\"code\":\"anna is +491511234567\"}\n" +
                   "not json at all 4915112345678\n";

        await new HelperStderrSink(Account, TimeProvider.System, new CapturingLogger<HelperStderrSink>(logs))
            .RunAsync(new MemoryStream(Encoding.UTF8.GetBytes(text)), CancellationToken.None);

        logs.Messages.ShouldContain(message => message.Contains("libraryWarning", StringComparison.Ordinal) && message.Contains(Account.ToString(), StringComparison.Ordinal));
        logs.Messages.Count(message => message.Contains(HelperFaultCodes.UnknownStderrCode, StringComparison.Ordinal)).ShouldBe(2);
        logs.AllText.ShouldNotContain(line => line.Contains("491511234567", StringComparison.Ordinal) || line.Contains("anna", StringComparison.Ordinal));
    }

    [Test]
    public async Task A_count_that_is_not_a_number_is_left_out_and_the_sink_keeps_reading()
    {
        var logs = new LogCapture();
        var text = "{\"level\":\"info\",\"code\":\"connected\",\"n\":\"x\"}\n" +
                   "{\"level\":\"info\",\"code\":\"disconnected\"}\n";

        await new HelperStderrSink(Account, TimeProvider.System, new CapturingLogger<HelperStderrSink>(logs))
            .RunAsync(new MemoryStream(Encoding.UTF8.GetBytes(text)), CancellationToken.None);

        logs.Messages.ShouldContain(message => message.Contains(" connected", StringComparison.Ordinal));
        logs.Messages.ShouldContain(message => message.Contains("disconnected", StringComparison.Ordinal));
    }

    [Test]
    public async Task A_stderr_flood_is_capped_per_minute()
    {
        var logs = new LogCapture();
        var flood = string.Concat(Enumerable.Repeat("{\"level\":\"info\",\"code\":\"connected\"}\n", 500));

        await new HelperStderrSink(Account, new ManualTimeProvider(DateTimeOffset.UnixEpoch), new CapturingLogger<HelperStderrSink>(logs))
            .RunAsync(new MemoryStream(Encoding.UTF8.GetBytes(flood)), CancellationToken.None);

        logs.Messages.Count(message => message.Contains("connected", StringComparison.Ordinal)).ShouldBe(120);
        logs.Messages.ShouldContain(message => message.Contains(HelperFaultCodes.StderrDropped, StringComparison.Ordinal) && message.Contains("380", StringComparison.Ordinal));
    }
}
