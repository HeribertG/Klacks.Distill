// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Klacks.Distill.Api.Infrastructure.OwnerNotifications;

/// <summary>
/// The extra parameters of a refusal: how many seconds to wait after a flood answer.
/// </summary>
/// <param name="RetryAfter">Seconds to wait before the next call</param>
internal sealed record TelegramBotErrorParameters([property: JsonPropertyName("retry_after")] int? RetryAfter);
