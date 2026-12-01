// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Exceptions;

/// <summary>
/// Raised by the provider decorator when a request that is about to leave still holds a value the masking session would have replaced.
/// The text is fixed and names no value; nothing was sent.
/// </summary>
public sealed class PseudonymRefusedException() : Exception(PseudonymDefaults.UnmaskedValueRefusedError);
