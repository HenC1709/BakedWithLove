using System.Text.Json;
using BakedWithLove.Api.Features.Operations;

namespace BakedWithLove.Api.Tests.Operations;

public sealed class OperationFingerprintTests
{
    private const string Original = """{"draftVersion":3,"product":{"name":"A","slots":["midday","morning"]}}""";

    private static byte[] Hash(string json, string kind = "product.replace", string resource = "p1", int version = 1) =>
        OperationFingerprint.Compute(new(Guid.NewGuid(), kind, resource, JsonSerializer.Deserialize<JsonElement>(json)), version);

    [Fact]
    public void VersionOneHasStableVectorIndependentOfRepresentationAndRequestId()
    {
        var hash = Hash(Original);
        Assert.Equal("3D86F3B449FAECF5CB8AD43790010898E4E0285CAEF2F194357E7EC65BC417B7", Convert.ToHexString(hash));
        Assert.Equal(hash, Hash("""
            { "product": { "slots": ["morning","midday"], "name": "\u0041" }, "draftVersion": 3 }
            """));
        Assert.Throws<NotSupportedException>(() => Hash(Original, version: 999));
    }

    [Fact]
    public void TypeResourceTextNullAndExpectedVersionsRemainDistinct()
    {
        var hash = Hash(Original);
        Assert.NotEqual(hash, Hash(Original, "product.create"));
        Assert.NotEqual(hash, Hash(Original, resource: "P1"));
        Assert.NotEqual(hash, Hash(Original.Replace("3", "4")));
        Assert.NotEqual(hash, Hash(Original.Replace("A", "A ")));
        Assert.NotEqual(Hash("{}"), Hash("""{"name":null}"""));
        Assert.NotEqual(Hash("""{"baseRevisionId":"r1"}"""), Hash("""{"baseRevisionId":"r2"}"""));
    }

    [Fact]
    public void OnlyBatchItemsAndProductSlotsAreSets()
    {
        const string a = """{"items":[{"productId":"p1","stockVersion":1},{"productId":"p2","stockVersion":2}]}""";
        const string b = """{"items":[{"stockVersion":2,"productId":"p2"},{"productId":"p1","stockVersion":1}]}""";
        Assert.Equal(Hash(a, "availability.batch"), Hash(b, "availability.batch"));
        Assert.NotEqual(Hash(a, "availability.batch"), Hash(b.Replace(":2", ":3"), "availability.batch"));
        Assert.NotEqual(Hash(a, "gallery.replace"), Hash(b, "gallery.replace"));
        Assert.NotEqual(Hash("""{"milestones":[1,2]}""", "site.replace"), Hash("""{"milestones":[2,1]}""", "site.replace"));
    }

    [Theory]
    [InlineData("""{"product":{"slots":["morning","morning"]}}""", "product.replace")]
    [InlineData("""{"items":[{"productId":"a"},{"productId":"a"}]}""", "availability.batch")]
    [InlineData("""{"draftVersion":1,"draftVersion":2}""", "draft.discard")]
    [InlineData("""{"draftVersion":1.5}""", "draft.discard")]
    public void AmbiguousInputsAreRejected(string json, string kind) =>
        Assert.Throws<JsonException>(() => Hash(json, kind));
}
