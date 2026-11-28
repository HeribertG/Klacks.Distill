// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Runtime.CompilerServices;
using Klacks.Distill.Api.Application.Commands;
using Shouldly;

namespace Klacks.Distill.Tests.Architecture;

/// <summary>
/// No record of the application or domain layer or of the Telegram infrastructure prints a secret: for every record with a string
/// property whose name ends in Password, Token, Secret, ApiKey, Code, ApiHash, Session, SessionBase64, PhoneNumber or PhoneCodeHash
/// (directly, or on a class or record it holds), the generated <c>ToString()</c> must not
/// contain the property's value. A record that carries a secret overrides <c>PrintMembers</c> and leaves the secret out.
/// </summary>
[TestFixture]
public class SecretToStringGuardTests
{
    private const string Marker = "secret-value-marker-7f3e";
    private const string CloneMethodName = "<Clone>$";

    private static readonly string[] SecretSuffixes =
        ["Password", "Token", "Secret", "ApiKey", "Code", "ApiHash", "Session", "SessionBase64", "PhoneNumber", "PhoneCodeHash"];

    private static readonly string[] ScannedNamespaces =
        ["Klacks.Distill.Api.Application", "Klacks.Distill.Api.Domain", "Klacks.Distill.Api.Infrastructure.Telegram"];

    [Test]
    public void No_record_prints_a_secret_in_its_string_form()
    {
        var records = typeof(RenewSlackTokenCommand).Assembly.GetTypes()
            .Where(type => IsRecord(type) && !type.ContainsGenericParameters
                && ScannedNamespaces.Any(scanned => type.Namespace?.StartsWith(scanned, StringComparison.Ordinal) == true))
            .ToList();

        var offenders = records
            .Where(type => SecretProperties(type).Any() || HeldSecretHolders(type).Any())
            .Where(type => PrintsSecret(type))
            .Select(type => type.FullName)
            .ToList();

        records.ShouldNotBeEmpty();
        offenders.ShouldBeEmpty("Override PrintMembers in these records so that ToString() leaves the secret out.");
    }

    [Test]
    public void The_guard_sees_the_commands_that_carry_a_secret()
    {
        SecretProperties(typeof(RenewSlackTokenCommand)).Select(property => property.Name).ShouldBe(["UserToken"]);
        SecretProperties(typeof(ChangeSourceAccountPasswordCommand)).Select(property => property.Name).ShouldBe(["Password"]);
    }

    private static bool PrintsSecret(Type type)
    {
        var instance = RuntimeHelpers.GetUninitializedObject(type);
        FillSecrets(instance);
        foreach (var holder in HeldSecretHolders(type))
        {
            var held = RuntimeHelpers.GetUninitializedObject(holder.PropertyType);
            FillSecrets(held);
            holder.SetValue(instance, held);
        }

        return instance.ToString()?.Contains(Marker, StringComparison.Ordinal) == true;
    }

    private static void FillSecrets(object instance)
    {
        foreach (var property in SecretProperties(instance.GetType()))
        {
            property.SetValue(instance, Marker);
        }
    }

    private static IEnumerable<PropertyInfo> SecretProperties(Type type) =>
        type.GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(property => property.PropertyType == typeof(string) && property.CanWrite
                && SecretSuffixes.Any(suffix => property.Name.EndsWith(suffix, StringComparison.Ordinal)));

    private static IEnumerable<PropertyInfo> HeldSecretHolders(Type type) =>
        type.GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(property => property.CanWrite && property.PropertyType.IsClass && property.PropertyType != typeof(string)
                && !property.PropertyType.ContainsGenericParameters && SecretProperties(property.PropertyType).Any());

    private static bool IsRecord(Type type) =>
        type.IsClass && type.GetMethod(CloneMethodName, BindingFlags.Instance | BindingFlags.Public) is not null;
}
