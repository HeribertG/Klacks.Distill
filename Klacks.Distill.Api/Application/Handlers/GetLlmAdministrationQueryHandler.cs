// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>Tells whether the IT locked the AI provider settings.</summary>
/// <param name="options">The section <c>Distill:Administration</c></param>
public sealed class GetLlmAdministrationQueryHandler(IOptions<AdministrationOptions> options)
    : IRequestHandler<GetLlmAdministrationQuery, LlmAdministrationSummary>
{
    public Task<LlmAdministrationSummary> Handle(GetLlmAdministrationQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(new LlmAdministrationSummary(options.Value.ProviderSettingsLocked));
}
