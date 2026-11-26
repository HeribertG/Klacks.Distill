// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

public interface ISecretProtector
{
    string Protect(string plainText);

    string Unprotect(string protectedText);
}