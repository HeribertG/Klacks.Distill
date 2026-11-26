// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services.Assistant.Providers;

namespace Klacks.Distill.Api.Domain.Models;

public sealed record ConfiguredLlm(ILLMProvider Provider, string ApiModelId);
