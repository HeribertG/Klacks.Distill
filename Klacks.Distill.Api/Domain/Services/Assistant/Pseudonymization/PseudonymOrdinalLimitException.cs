// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

/// <summary>
/// Thrown by <see cref="PseudonymMap"/> when one kind of pseudonym has used up its numbers. It is an
/// <see cref="InvalidOperationException"/> with the fixed text <see cref="PseudonymDefaults.OrdinalLimitError"/>, so the chat treats it
/// as before, and a caller that keeps a map across calls can catch exactly this case and start a new map. It never carries a value.
/// </summary>
public sealed class PseudonymOrdinalLimitException() : InvalidOperationException(PseudonymDefaults.OrdinalLimitError);
