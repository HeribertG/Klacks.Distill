// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Klacks.Distill.Api.Infrastructure.Speech;

/// <summary>
/// The chat template options of a request to the local cleanup service; thinking is always off.
/// </summary>
internal sealed record LocalCleanupTemplateOptions([property: JsonPropertyName("enable_thinking")] bool EnableThinking);
