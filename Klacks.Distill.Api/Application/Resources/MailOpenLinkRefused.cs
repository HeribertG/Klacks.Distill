// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The body of every answer of the open-link route except 200 and 404: Distill's own kind, never Microsoft's text.
/// </summary>
/// <param name="Kind">Why no address is offered</param>
public sealed record MailOpenLinkRefused(MailOpenLinkRefusal Kind);
