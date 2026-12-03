// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Mcp;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Klacks.Distill.Api.Presentation.Mcp;

/// <summary>
/// The four request handlers of the MCP server (list tools, call a tool, list resources, read a resource), registered with the SDK. Each
/// reads the token from the principal of the request (a request without one is refused), runs through <see cref="McpCallRecorder"/> so
/// exactly one row of the call log is written, and turns the answer of the application layer into the SDK's types. A tool that fails
/// is an error result with a fixed code; a call that waited too long for its token's previous call is the protocol error -32603 with
/// <see cref="McpServerTexts.Busy"/>; an unknown resource is the protocol error ResourceNotFound with a fixed text (the address is never
/// repeated); any other failure is the protocol error -32603 with <see cref="McpServerTexts.InternalError"/> and is logged by its type.
/// </summary>
/// <param name="tools">The tools a token may see</param>
/// <param name="calls">Runs a tool call</param>
/// <param name="resources">The knowledge resources</param>
/// <param name="recorder">Writes the call log</param>
/// <param name="logger">Receives the type of an unexpected exception</param>
public sealed class McpEndpointHandlers(
    McpToolCatalog tools,
    McpSkillCallHandler calls,
    McpKnowledgeResources resources,
    McpCallRecorder recorder,
    ILogger<McpEndpointHandlers> logger)
{
    public async ValueTask<ListToolsResult> ListToolsAsync(RequestContext<ListToolsRequestParams> request, CancellationToken cancellationToken)
    {
        var context = ContextOf(request);
        return await recorder.RecordAsync(context, McpCallMethod.ToolsList, report =>
        {
            report.Outcome = McpCallOutcome.Ok;
            return Task.FromResult(new ListToolsResult { Tools = tools.ToolsFor(context.AccessMode).Select(ToTool).ToList() });
        });
    }

    public async ValueTask<CallToolResult> CallToolAsync(RequestContext<CallToolRequestParams> request, CancellationToken cancellationToken)
    {
        var context = ContextOf(request);
        return await recorder.RecordAsync(context, McpCallMethod.ToolsCall, async report =>
        {
            McpToolCallResult result;
            try
            {
                result = await calls.CallAsync(context, request.Params?.Name, request.Params?.Arguments, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning("An MCP tool call failed ({ExceptionType})", exception.GetType().Name);
                throw new McpProtocolException(McpServerTexts.InternalError, McpErrorCode.InternalError);
            }

            report.Outcome = result.Outcome;
            report.Tool = result.Tool;
            report.ResultChars = result.Text.Length;
            if (result.Outcome == McpCallOutcome.Busy)
            {
                throw new McpProtocolException(McpServerTexts.Busy, McpErrorCode.InternalError);
            }

            return new CallToolResult { IsError = result.IsError, Content = [new TextContentBlock { Text = result.Text }] };
        });
    }

    public async ValueTask<ListResourcesResult> ListResourcesAsync(
        RequestContext<ListResourcesRequestParams> request, CancellationToken cancellationToken)
    {
        var context = ContextOf(request);
        return await recorder.RecordAsync(context, McpCallMethod.ResourcesList, report =>
        {
            report.Outcome = McpCallOutcome.Ok;
            return Task.FromResult(new ListResourcesResult { Resources = resources.List().Select(ToResource).ToList() });
        });
    }

    public async ValueTask<ReadResourceResult> ReadResourceAsync(
        RequestContext<ReadResourceRequestParams> request, CancellationToken cancellationToken)
    {
        var context = ContextOf(request);
        return await recorder.RecordAsync(context, McpCallMethod.ResourcesRead, report =>
        {
            var uri = request.Params?.Uri;
            if (!resources.TryRead(uri, out var text))
            {
                report.Outcome = McpCallOutcome.ResourceNotFound;
                throw new McpProtocolException(McpServerTexts.ResourceNotFound, McpErrorCode.ResourceNotFound);
            }

            report.Outcome = McpCallOutcome.Ok;
            report.ResultChars = text.Length;
            return Task.FromResult(new ReadResourceResult
            {
                Contents = [new TextResourceContents { Uri = uri!, MimeType = McpDefaults.KnowledgeMimeType, Text = text }],
            });
        });
    }

    private static McpCallContext ContextOf<TParams>(RequestContext<TParams> request)
    {
        var claims = McpPrincipalReader.Read(request.User!)
            ?? throw new McpProtocolException(McpServerTexts.NotSignedIn, McpErrorCode.InvalidRequest);
        return new McpCallContext(
            claims.TokenId, claims.AccessMode, claims.Masking, McpProtocolEraReader.Read(request.JsonRpcRequest.Context?.ProtocolVersion));
    }

    private static Tool ToTool(McpToolDescriptor descriptor) => new()
    {
        Name = descriptor.Name,
        Description = descriptor.Description,
        InputSchema = descriptor.InputSchema,
        Annotations = new ToolAnnotations { ReadOnlyHint = descriptor.ReadOnly, OpenWorldHint = false },
    };

    private static Resource ToResource(McpResourceDescriptor descriptor) => new()
    {
        Uri = descriptor.Uri,
        Name = descriptor.Name,
        Description = descriptor.Description,
        MimeType = descriptor.MimeType,
    };
}
