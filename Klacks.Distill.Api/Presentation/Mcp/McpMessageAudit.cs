// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Mcp;
using Klacks.Distill.Api.Domain.Enums;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Klacks.Distill.Api.Presentation.Mcp;

/// <summary>
/// The incoming message filter that writes the call log rows of the two requests the SDK answers by itself, server/discover (a
/// 2026-07-28 client) and initialize (an older client): they have no handler of ours. Both are recorded through
/// <see cref="McpCallRecorder"/> like every other call, from the token of the request; a message of any other method, or without a
/// token, passes through untouched. The era follows the method: discover is modern, initialize is legacy.
/// </summary>
public static class McpMessageAudit
{
    public static McpMessageHandler Wrap(McpMessageHandler next) => async (context, cancellationToken) =>
    {
        if (context.JsonRpcMessage is not JsonRpcRequest { Method: RequestMethods.ServerDiscover or RequestMethods.Initialize } request
            || context.User is not { } user
            || McpPrincipalReader.Read(user) is not { } claims
            || context.Services?.GetService(typeof(McpCallRecorder)) is not McpCallRecorder recorder)
        {
            await next(context, cancellationToken);
            return;
        }

        var legacy = request.Method == RequestMethods.Initialize;
        var call = new McpCallContext(
            claims.TokenId, claims.AccessMode, claims.Masking, legacy ? McpProtocolEra.Legacy : McpProtocolEra.Modern);
        await recorder.RecordAsync(
            call,
            legacy ? McpCallMethod.Initialize : McpCallMethod.ServerDiscover,
            async report =>
            {
                await next(context, cancellationToken);
                report.Outcome = McpCallOutcome.Ok;
            });
    };
}
