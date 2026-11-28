// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Constants;

/// <summary>
/// Texts of the validation errors the LLM settings routes add themselves. Like every rule text of this API they name the field and the
/// rule only and never repeat a submitted value.
/// </summary>
public static class LlmSettingsErrorTexts
{
    public const string EndpointNotAllowed = "The field BaseUrl is not an allowed endpoint.";
    public const string NameEmptyAfterCleaning = "The field ProviderName is empty after cleaning.";
}
