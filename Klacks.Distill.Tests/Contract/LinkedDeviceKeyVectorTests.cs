// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Tests.LinkedDevices;
using Shouldly;

namespace Klacks.Distill.Tests.Contract;

[TestFixture]
public class LinkedDeviceKeyVectorTests
{
    [Test]
    public void The_reference_hash_reproduces_every_published_vector_and_each_key_passes_the_domain_rule()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(ContractFiles.IdKeyVectors));
        var idKey = Convert.FromBase64String(document.RootElement.GetProperty("idKey").GetString()!);
        foreach (var vector in document.RootElement.GetProperty("vectors").EnumerateArray())
        {
            var key = vector.GetProperty("key").GetString();
            LinkedDeviceKeyReference.Compute(idKey, vector.GetProperty("network").GetString()!, vector.GetProperty("canonicalId").GetString()!)
                .ShouldBe(key);
            LinkedDeviceMessageId.IsKey(key).ShouldBeTrue();
        }
    }
}
