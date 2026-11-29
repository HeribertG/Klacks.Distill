// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// A started linking helper, or why none could start.
/// </summary>
/// <param name="Session">The linking helper, or null</param>
/// <param name="Reason">Why no helper could start, or null</param>
public sealed record LinkSessionOpening(ILinkedDeviceLinkSession? Session, HelperUnavailableReason? Reason);
