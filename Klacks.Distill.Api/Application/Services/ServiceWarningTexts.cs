// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The three texts of the warning note in one language, each with the placeholder <c>{0}</c> for the service's name.
/// </summary>
internal sealed record ServiceWarningTexts(string Topic, string Advice, string Reason);
