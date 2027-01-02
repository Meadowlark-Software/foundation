using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Validation;

namespace Meadowlark.Foundation.Web.Tests;

// Checks the refusal on the .NET runtime, where no rule is missing. test/Web.SignIn.Native checks it with native AOT.
public sealed partial class KeptRequestTypesTests
{
    [Fact]
    public void ATypeInAJsonContextIsAcceptedWithEverythingItHolds()
    {
        Require((Crate crate) => { });
        Require((List<Crate> crates) => { });
    }

    [Fact]
    public void ATypeInNoJsonContextIsRefusedNamingIt()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Require((Pallet pallet) => { }));

        Assert.Contains("[JsonSerializable(typeof(Pallet))]", error.Message, StringComparison.Ordinal);
    }

    // Reflection gives JSON metadata for any type, but keeps no property.
    [Fact]
    public void MetadataMadeByReflectionIsNotEnough() =>
        Assert.Throws<InvalidOperationException>(() => Require((Pallet pallet) => { }, readsByReflection: true));

    [Fact]
    public void AListInNoContextIsNotMistakenForAService() =>
        Assert.Throws<InvalidOperationException>(() => Require((IEnumerable<Pallet> pallets) => { }));

    // A dictionary was accepted without its values' type, whose rules trimming could then remove.
    [Fact]
    public void ADictionaryIsRequiredWithTheTypeOfItsValues()
    {
        Require((Dictionary<string, Crate> crates) => { });
        Require((Dictionary<string, int> counts) => { });
        Assert.Throws<InvalidOperationException>(() => Require((Dictionary<string, Pallet> pallets) => { }));
    }

    [Fact]
    public void ATypeInsideAsParametersIsRequiredToo() =>
        Assert.Throws<InvalidOperationException>(() => Require(([AsParameters] Search search) => { }));

    [Fact]
    public void WhatHasNoRulesToLoseIsAccepted()
    {
        Require((int count, string? name, Guid[] keys, HttpContext context, CancellationToken token) => { });
        Require((Scale scale, IEnumerable<Scale> scales) => { });
        Require(([FromServices] Pallet pallet) => { });
        Require(([SkipValidation] Pallet pallet) => { });
        Require((Tenant tenant) => { });
    }

    private static void Require(Delegate handler, bool readsByReflection = false)
    {
        var services = new ServiceCollection().AddSingleton<Scale>().ConfigureHttpJsonOptions(json =>
        {
            if (!readsByReflection)
            {
                json.SerializerOptions.TypeInfoResolverChain.Clear();
            }

            json.SerializerOptions.TypeInfoResolverChain.Insert(0, CrateJson.Default);
        });
        using var provider = services.BuildServiceProvider();
        KeptRequestTypes.Require(handler.Method, provider);
    }

    internal sealed record Crate([property: Required] string Label, IReadOnlyList<Box> Boxes);

    internal sealed record Box([property: Range(1, 9)] int Size);

    internal sealed record Pallet([property: Range(1, 9)] int Size);

    internal sealed record Search(string? Text, Pallet Pallet);

    internal sealed class Scale;

    [SkipValidation]
    internal sealed record Tenant(string Name);

    [JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
    [JsonSerializable(typeof(Crate))]
    [JsonSerializable(typeof(List<Crate>))]
    [JsonSerializable(typeof(Dictionary<string, Crate>))]
    private sealed partial class CrateJson : JsonSerializerContext;
}
