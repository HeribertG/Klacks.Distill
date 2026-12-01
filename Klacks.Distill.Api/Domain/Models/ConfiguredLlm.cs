// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services.Assistant.Providers;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// The provider of the default model and its model id. <paramref name="LocalCandidateBaseUrl"/> is the stored base URL when the
/// provider is the generic OpenAI-compatible client, which really talks to that address, and null for every named cloud client,
/// which never counts as local whatever its stored URL says. The assistant uses it to decide whether a call stays in the house.
/// </summary>
/// <param name="Provider">The configured provider client</param>
/// <param name="ApiModelId">The provider-side model id</param>
/// <param name="LocalCandidateBaseUrl">The base URL the local rule may judge, or null</param>
public sealed record ConfiguredLlm(ILLMProvider Provider, string ApiModelId, string? LocalCandidateBaseUrl = null);
