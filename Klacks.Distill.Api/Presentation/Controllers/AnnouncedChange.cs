// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Controllers;

/// <summary>
/// The one answer to a protected change a restricted session asked for: 202 with the moment from which the session may send it again to
/// have it done (<see cref="AnnouncedChangeResponse"/>). The UI tells it from a done change by the status alone.
/// </summary>
public static class AnnouncedChange
{
    /// <param name="effectiveUtc">From when the change may be done</param>
    public static IActionResult Answer(DateTime effectiveUtc) =>
        new ObjectResult(new AnnouncedChangeResponse(DateTime.SpecifyKind(effectiveUtc, DateTimeKind.Utc)))
        {
            StatusCode = StatusCodes.Status202Accepted,
        };
}
