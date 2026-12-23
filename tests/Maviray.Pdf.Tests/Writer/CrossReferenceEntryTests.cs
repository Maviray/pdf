using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Writer;

public sealed class CrossReferenceEntryTests
{
    [Fact]
    public void AnEntryAtAnOffsetGivesItsOffset()
    {
        var entry = CrossReferenceEntry.AtOffset(9_999_999_999);

        Assert.True(entry.IsWritten);
        Assert.False(entry.IsInObjectStream);
        Assert.Equal(9_999_999_999, entry.Offset);
    }

    [Fact]
    public void AnEntryInAnObjectStreamGivesItsStreamAndIndex()
    {
        var entry = CrossReferenceEntry.InObjectStream(8_388_607, 99);

        Assert.True(entry.IsWritten);
        Assert.True(entry.IsInObjectStream);
        Assert.Equal(8_388_607, entry.StreamNumber);
        Assert.Equal(99, entry.Index);
    }

    [Fact]
    public void AnUnwrittenEntryHasNoOffset()
    {
        var error = Assert.Throws<InvalidOperationException>(() => CrossReferenceEntry.Unwritten.Offset);

        Assert.Equal("The object isn't written at the top level, so it has no offset.", error.Message);
    }

    [Fact]
    public void AnEntryInAnObjectStreamHasNoOffset()
    {
        var error = Assert.Throws<InvalidOperationException>(() => CrossReferenceEntry.InObjectStream(0, 0).Offset);

        Assert.Equal("The object isn't written at the top level, so it has no offset.", error.Message);
    }

    [Fact]
    public void AnUnwrittenEntryHasNoStreamOrIndex()
    {
        var entry = CrossReferenceEntry.Unwritten;

        Assert.Equal("The object isn't in an object stream.", Assert.Throws<InvalidOperationException>(() => entry.StreamNumber).Message);
        Assert.Equal("The object isn't in an object stream.", Assert.Throws<InvalidOperationException>(() => entry.Index).Message);
    }

    [Fact]
    public void AnEntryAtAnOffsetHasNoStreamOrIndex()
    {
        var entry = CrossReferenceEntry.AtOffset(0);

        Assert.Equal("The object isn't in an object stream.", Assert.Throws<InvalidOperationException>(() => entry.StreamNumber).Message);
        Assert.Equal("The object isn't in an object stream.", Assert.Throws<InvalidOperationException>(() => entry.Index).Message);
    }
}
