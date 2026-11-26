// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.Shared;

public class OpenAIFunction
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public OpenAIFunctionParameters Parameters { get; set; } = new();
}