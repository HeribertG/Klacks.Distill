// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Limits of a provider the owner creates or changes. The id is a path segment of the provider routes, so it holds only letters, digits,
/// underscore and hyphen. The API version may be sent as a request header (Anthropic), so it holds only header-safe characters.
/// A lower priority number comes first in the model update.
/// </summary>
public static class LlmProviderRules
{
    public const string IdPattern = @"^[a-zA-Z0-9_-]{1,50}\z";
    public const string ApiVersionPattern = @"^[a-zA-Z0-9._-]{1,50}\z";
    public const int NameMaxLength = 100;
    public const int MinPriority = 1;
    public const int MaxPriority = 100;
    public const int DefaultPriority = 50;
}
