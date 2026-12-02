// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// Builds the <see cref="LocalSpeechTarget"/> of a handler test from a configured address.
/// </summary>
internal static class TestSpeechTarget
{
    internal const string LocalAddress = "http://127.0.0.1:5095/";
    internal const string RemoteAddress = "https://stt.example.org/";

    internal static LocalSpeechTarget Create(string address = LocalAddress) =>
        new(Options.Create(new SpeechServiceOptions { LocalSttUrl = address }));
}
