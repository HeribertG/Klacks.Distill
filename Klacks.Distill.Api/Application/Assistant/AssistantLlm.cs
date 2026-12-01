// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

namespace Klacks.Distill.Api.Application.Assistant;

/// <summary>
/// The model of one assistant turn: the provider to call, which already restores what the model writes (a plain provider when nothing is
/// masked), the session that pseudonymises the turn's raw inputs and restores its tool arguments, and the provider-side model id.
/// </summary>
/// <param name="Provider">The provider to call</param>
/// <param name="Session">The masking session, or the pass-through session</param>
/// <param name="ApiModelId">The provider-side model id for the request</param>
public sealed record AssistantLlm(ILLMProvider Provider, IPseudonymSession Session, string ApiModelId);
