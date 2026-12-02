// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Presentation.Hosting;
using Microsoft.AspNetCore.Http;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The wire form of the assistant stream: the headers it sends on begin, each event as one "event:" line and one "data:" line of JSON
/// followed by a blank line, and the guarantee that no text can split an event or forge another one.
/// </summary>
[TestFixture]
public class SseWriterTests
{
    private DefaultHttpContext _context = null!;
    private MemoryStream _body = null!;
    private SseWriter _writer = null!;

    [SetUp]
    public void SetUp()
    {
        _body = new MemoryStream();
        _context = new DefaultHttpContext();
        _context.Response.Body = _body;
        _writer = new SseWriter(_context.Response);
    }

    [Test]
    public async Task Begin_sets_the_status_the_event_stream_type_and_the_proxy_hint_and_no_connection_header()
    {
        await _writer.BeginAsync(CancellationToken.None);

        _context.Response.StatusCode.ShouldBe(StatusCodes.Status200OK);
        _context.Response.ContentType.ShouldBe("text/event-stream");
        _context.Response.Headers["X-Accel-Buffering"].ToString().ShouldBe("no");
        _context.Response.Headers.ContainsKey("Connection").ShouldBeFalse();
    }

    [Test]
    public async Task An_event_is_written_as_an_event_line_a_data_line_and_a_blank_line()
    {
        await _writer.BeginAsync(CancellationToken.None);

        await _writer.WriteAsync(AssistantStreamEvent.FunctionResult("list_notes", true), CancellationToken.None);
        await _writer.WriteAsync(AssistantStreamEvent.Done(0), CancellationToken.None);

        Text().ShouldBe(
            "event: function_result\ndata: {\"skill\":\"list_notes\",\"success\":true}\n\n"
            + "event: done\ndata: {\"skillsUsed\":0}\n\n");
    }

    [Test]
    public async Task An_error_event_carries_the_code_as_a_word()
    {
        await _writer.BeginAsync(CancellationToken.None);

        await _writer.WriteAsync(AssistantStreamEvent.Error(AssistantErrorCode.BudgetUsedUp), CancellationToken.None);

        Text().ShouldBe("event: error\ndata: {\"code\":\"BudgetUsedUp\"}\n\n");
    }

    [Test]
    public async Task A_text_with_line_breaks_stays_one_data_line_and_cannot_forge_an_event()
    {
        await _writer.BeginAsync(CancellationToken.None);

        await _writer.WriteAsync(AssistantStreamEvent.Content("a\n\nevent: done\ndata: {}\r\n\r\nü"), CancellationToken.None);

        var lines = Text().Split('\n');
        lines.Count(line => line.StartsWith("event:", StringComparison.Ordinal)).ShouldBe(1);
        lines.Count(line => line.StartsWith("data:", StringComparison.Ordinal)).ShouldBe(1);
        Text().ShouldEndWith("\n\n");
        Text().IndexOf("\n\n", StringComparison.Ordinal).ShouldBe(Text().Length - 2);
    }

    private string Text() => Encoding.UTF8.GetString(_body.ToArray());
}
