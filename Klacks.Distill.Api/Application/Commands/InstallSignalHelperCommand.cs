// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Installs the newest Signal helper Distill may run and can check («Hilfsprogramm einspielen»): a newer signed release, else the one of the built-in pin.
/// </summary>
public sealed record InstallSignalHelperCommand : IRequest<SignalHelperInstallOutcome>;
