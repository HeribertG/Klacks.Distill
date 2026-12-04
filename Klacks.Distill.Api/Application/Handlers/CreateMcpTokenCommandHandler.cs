// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Mcp;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Creates a personal MCP token. The label is trimmed and must be one to <see cref="FieldLimits.McpLabelLength"/> characters without a
/// control character; only <see cref="McpAccessMode.Read"/> is offered; at most <see cref="McpDefaults.MaxActiveTokens"/> tokens may
/// be active, checked and stored in one atomic step of the repository. The token lives <see cref="McpDefaults.PersonalTokenLifetimeDays"/> days. Only its hash is stored; the string is in the
/// answer once. In the internet mode no token is created (MCP waits for its own sign-in there).
/// </summary>
/// <param name="tokens">Stores the token and counts the active ones</param>
/// <param name="deployment">The <c>Distill:Deployment</c> configuration</param>
/// <param name="time">Names the time of creation</param>
public sealed class CreateMcpTokenCommandHandler(IMcpTokenRepository tokens, IOptions<DeploymentOptions> deployment, TimeProvider time)
    : IRequestHandler<CreateMcpTokenCommand, CreateMcpTokenOutcome>
{
    public async Task<CreateMcpTokenOutcome> Handle(CreateMcpTokenCommand request, CancellationToken cancellationToken)
    {
        if (deployment.Value.IsInternet)
        {
            return Refused(CreateMcpTokenResult.NotAvailableInInternetMode);
        }

        var label = request.Input.Label?.Trim() ?? string.Empty;
        if (label.Length is 0 or > FieldLimits.McpLabelLength || label.Any(char.IsControl))
        {
            return Refused(CreateMcpTokenResult.LabelInvalid);
        }

        if (request.Input.AccessMode != McpAccessMode.Read)
        {
            return Refused(CreateMcpTokenResult.AccessModeNotAvailable);
        }

        var now = time.GetUtcNow().UtcDateTime;
        var generated = McpTokenGenerator.Generate();
        var token = new McpAccessToken
        {
            Id = Guid.NewGuid(),
            OwnerId = SingleRowIds.OwnerAccount,
            Label = label,
            TokenHash = generated.Hash,
            DisplaySuffix = generated.DisplaySuffix,
            Kind = McpTokenKind.Personal,
            AccessMode = request.Input.AccessMode,
            Masking = request.Input.Masking,
            CreatedUtc = now,
            ExpiresUtc = now.AddDays(McpDefaults.PersonalTokenLifetimeDays),
        };
        if (!await tokens.AddWithinLimitAsync(token, McpDefaults.MaxActiveTokens, now, cancellationToken))
        {
            return Refused(CreateMcpTokenResult.TooManyTokens);
        }

        return new CreateMcpTokenOutcome(
            CreateMcpTokenResult.Created,
            new McpTokenCreated(
                token.Id, token.Label, token.DisplaySuffix, token.Masking, token.AccessMode, token.CreatedUtc, token.ExpiresUtc, generated.PlainKey));
    }

    private static CreateMcpTokenOutcome Refused(CreateMcpTokenResult result) => new(result, null);
}
