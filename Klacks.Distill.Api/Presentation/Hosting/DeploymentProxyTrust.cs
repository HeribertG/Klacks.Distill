// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Hosting;

/// <summary>
/// How the reverse proxy is trusted, decided once at the start from the section <c>Distill:Deployment</c> and the configured listeners;
/// the forwarded headers and the socket file mode read it from here and never from the configuration again.
/// </summary>
/// <param name="TrustsUnixSocket">True in the internet mode when every listener is a unix domain socket and no proxy network is set:
/// the socket is the trusted proxy</param>
/// <param name="UnixSocketPaths">The socket files the API listens on, in any mode</param>
public sealed record DeploymentProxyTrust(bool TrustsUnixSocket, IReadOnlyList<string> UnixSocketPaths);
