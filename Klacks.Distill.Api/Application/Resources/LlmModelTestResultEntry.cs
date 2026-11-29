// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

public sealed record LlmModelTestResultEntry(string ApiModelId, string ModelName, bool Passed, ModelTestErrorKind? ErrorKind, int DurationMs);
