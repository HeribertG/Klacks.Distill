// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Assistant.Greeting;

/// <summary>
/// The part of the day in the installation's time zone: before noon, until six in the evening, and after that.
/// </summary>
public enum StartGreetingDaypart
{
    Morning,
    Afternoon,
    Evening,
}
