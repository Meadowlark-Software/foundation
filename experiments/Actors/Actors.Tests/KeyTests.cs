namespace Meadowlark.Foundation.Actors.Tests;

public sealed class KeyTests
{
    private static readonly Guid Id = Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e");

    [Fact]
    public void AKeyReadsBackAsItWasWritten()
    {
        ReadsBack(ActorKeys.OfString, "ann", "ann");
        ReadsBack(ActorKeys.OfGuid, Id, "0f8fad5b-d9cb-469f-a165-70867728950e");
        ReadsBack(ActorKeys.OfInt32, -42, "-42");
        ReadsBack(ActorKeys.OfInt64, long.MaxValue, "9223372036854775807");
        Assert.Equal("7", AccountMessage.Kind.EncodeKey(new AccountId(7)));
        Assert.Equal(new AccountId(7), Assert.IsType<DecodeOutcome<AccountId>.Decoded>(AccountMessage.Kind.DecodeKey("7")).Message);
    }

    [Theory]
    [InlineData("", "non-empty")]
    [InlineData("1/2", "contain no '/'")]
    [InlineData("ann", "'ann' is not a key of 'accounts'")]
    [InlineData("99999999999", "'99999999999' is not a key of 'accounts'")]
    [InlineData("042", "Expected the key '42'")]
    [InlineData(" 42", "Expected the key '42'")]
    [InlineData("+42", "Expected the key '42'")]
    public void TextThatIsNotAKeyIsRefusedWithWhatIsWrong(string text, string expected)
    {
        var outcome = AccountMessage.Kind.DecodeKey(text);

        Assert.Contains(expected, Assert.IsType<DecodeOutcome<AccountId>.Malformed>(outcome).Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void AGuidWrittenAnotherWayIsNotASecondNameForItsActor()
    {
        var kind = KindOf(ActorKeys.OfGuid);

        Assert.IsType<DecodeOutcome<Guid>.Malformed>(kind.DecodeKey(Id.ToString("N")));
        Assert.IsType<DecodeOutcome<Guid>.Malformed>(kind.DecodeKey(Id.ToString("D").ToUpperInvariant()));
    }

    [Theory]
    [InlineData("")]
    [InlineData("a/b")]
    public void AKeyThatCannotNameAnActorIsRefused(string key) =>
        Assert.Throws<ArgumentException>(() => VaultMessage.Kind.EncodeKey(key));

    private static void ReadsBack<TKey>(ActorKey<TKey> key, TKey value, string text)
    {
        var kind = KindOf(key);
        Assert.Equal(text, kind.EncodeKey(value));
        Assert.Equal(value, Assert.IsType<DecodeOutcome<TKey>.Decoded>(kind.DecodeKey(text)).Message);
    }

    private static ActorKind<int, TKey> KindOf<TKey>(ActorKey<TKey> key) => new("things", key, WireValues.OfInt32, new WireReplies());
}
