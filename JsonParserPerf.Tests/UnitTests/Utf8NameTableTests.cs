using System.Text;
using JsonParserPerf.Protobuf.Deserialization;

namespace JsonParserPerf.Tests.UnitTests;

public class Utf8NameTableTests
{
    private static Utf8NameTable Table(params string[] names)
    {
        return new Utf8NameTable(names.Select((name, i) => (Encoding.UTF8.GetBytes(name), i)).ToArray());
    }

    [Theory]
    [InlineData("a", 0)]
    [InlineData("ab", 1)]
    [InlineData("abc", 2)]
    [InlineData("abcd", 3)]
    [InlineData("payloadNameField", 4)]
    [InlineData("payload_name_field", 5)]
    public void TryGetValue_KnownName_ShouldReturnItsValue(string name, int expected)
    {
        // Arrange
        var table = Table("a", "ab", "abc", "abcd", "payloadNameField", "payload_name_field");

        // Act
        var found = table.TryGetValue(Encoding.UTF8.GetBytes(name), out var value);

        // Assert
        found.Should().BeTrue();
        value.Should().Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("b")]
    [InlineData("abce")]
    [InlineData("payloadNameFielD")]
    public void TryGetValue_UnknownName_ShouldReturnFalse(string name)
    {
        // Arrange
        var table = Table("a", "ab", "abc", "abcd", "payloadNameField");

        // Act
        var found = table.TryGetValue(Encoding.UTF8.GetBytes(name), out _);

        // Assert
        found.Should().BeFalse();
    }

    [Fact]
    public void TryGetValue_NamesWithSameLengthAndEnds_ShouldReturnEachValue()
    {
        // Arrange: same length, first 4 and last 4 bytes, so the same hash.
        var table = Table("field_a_value", "field_b_value", "field_c_value");

        // Act
        table.TryGetValue("field_a_value"u8, out var a);
        table.TryGetValue("field_b_value"u8, out var b);
        table.TryGetValue("field_c_value"u8, out var c);
        var missing = table.TryGetValue("field_d_value"u8, out _);

        // Assert
        (a, b, c).Should().Be((0, 1, 2));
        missing.Should().BeFalse();
    }

    [Fact]
    public void TryGetValue_RepeatedName_ShouldReturnFirstValue()
    {
        // Arrange
        var table = Table("id", "name", "id");

        // Act
        table.TryGetValue("id"u8, out var value);

        // Assert
        value.Should().Be(0);
    }

    [Fact]
    public void TryGetValue_EmptyTable_ShouldReturnFalse()
    {
        // Arrange
        var table = Table();

        // Act
        var found = table.TryGetValue("id"u8, out _);

        // Assert
        found.Should().BeFalse();
    }
}
