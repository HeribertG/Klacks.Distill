// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Mvc;

namespace Klacks.Distill.Api.Presentation.Security;

/// <summary>Marks an AI provider write that the IT lock refuses (<see cref="ProviderSettingsLockFilter"/>).</summary>
public sealed class ProviderSettingsLockAttribute() : TypeFilterAttribute(typeof(ProviderSettingsLockFilter));
