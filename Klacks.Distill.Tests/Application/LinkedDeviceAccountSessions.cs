// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using NSubstitute;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// Builds the linked-device session for handler tests that never reach a WhatsApp or Signal account: substitutes for the supervisor
/// and the link flow, a real lock.
/// </summary>
internal static class LinkedDeviceAccountSessions
{
    internal static LinkedDeviceAccountSession Unused(ISourceAccountRepository repository) =>
        new(repository, Substitute.For<ILinkedDeviceHelpers>(), new LinkedDeviceLock(TimeProvider.System), Substitute.For<ILinkedDeviceLinkRemoval>());
}
