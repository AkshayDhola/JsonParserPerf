using System.Text;
using System.Text.Json;
using Google.Protobuf.WellKnownTypes;
using JsonParserPerf.Protobuf.Deserialization.WellKnown;

namespace JsonParserPerf.Tests.UnitTests;

public class FieldMaskReaderTests
{
    [Fact]
    public void Read_CamelCasePaths_ShouldReturnSnakeCasePaths()
    {
        // Arrange
        const string json = "\"stringValueField,timestampField,plain\"";

        // Act
        var mask = TestFactory.ReadValue<FieldMaskReader, FieldMask>(json);

        // Assert
        mask.Paths.Should().Equal("string_value_field", "timestamp_field", "plain");
    }

    [Theory]
    [InlineData("a, bC,,dE", new[] { "a", " b_c", "d_e" })]
    [InlineData(",a,", new[] { "a" })]
    public void Read_SeparatorsAndSpaces_ShouldMatchGoogleParser(string paths, string[] expected)
    {
        // Arrange
        var json = TestFactory.Quote(paths);
        var google = TestFactory.GoogleParser.Parse<FieldMask>(json);

        // Act
        var mask = TestFactory.ReadValue<FieldMaskReader, FieldMask>(json);

        // Assert
        mask.Paths.Should().Equal(expected);
        mask.Paths.Should().Equal(google.Paths);
    }

    [Theory]
    [InlineData("naïveField")]
    [InlineData("crèmeBrûlée.côtéNord")]
    [InlineData("münchen")]
    public void Read_NonAsciiCamelCasePath_ShouldMatchGoogleParser(string path)
    {
        // Arrange
        var json = TestFactory.Quote(path);
        var google = TestFactory.GoogleParser.Parse<FieldMask>(json);

        // Act
        var mask = TestFactory.ReadValue<FieldMaskReader, FieldMask>(json);

        // Assert
        mask.Paths.Should().Equal(google.Paths);
    }

    [Fact]
    public void Read_LongCamelCasePath_ShouldReturnSnakeCasePath()
    {
        // Arrange
        var camel = string.Concat(Enumerable.Repeat("abcD", 100));
        var snake = string.Concat(Enumerable.Repeat("abc_d", 100));

        // Act
        var mask = TestFactory.ReadValue<FieldMaskReader, FieldMask>(TestFactory.Quote(camel));

        // Assert
        mask.Paths.Should().Equal(snake);
    }

    [Fact]
    public void Read_EmptyString_ShouldReturnNoPaths()
    {
        // Arrange
        const string json = "\"\"";

        // Act
        var mask = TestFactory.ReadValue<FieldMaskReader, FieldMask>(json);

        // Assert
        mask.Paths.Should().BeEmpty();
    }

    [Fact]
    public void Read_EscapedPath_ShouldUnescapeBeforeConverting()
    {
        // Arrange
        const string json = "\"string\\u0056alueField\"";

        // Act
        var mask = TestFactory.ReadValue<FieldMaskReader, FieldMask>(json);

        // Assert
        mask.Paths.Should().Equal("string_value_field");
    }

    [Fact]
    public void Read_SnakeCasePath_ShouldThrowJsonException()
    {
        // Arrange
        const string json = "\"string_value_field\"";

        // Act
        var act = () => TestFactory.ReadValue<FieldMaskReader, FieldMask>(json);

        // Assert
        act.Should().Throw<JsonException>().WithMessage("*camelCase*");
    }

    [Fact]
    public void Read_NumberToken_ShouldThrowJsonException()
    {
        // Arrange
        const string json = "5";

        // Act
        var act = () => TestFactory.ReadValue<FieldMaskReader, FieldMask>(json);

        // Assert
        act.Should().Throw<JsonException>().WithMessage("Expected a string*");
    }

    [Theory]
    [InlineData("aX")]
    [InlineData("fooBaX")]
    public void Read_MalformedUtf8_ShouldThrow(string path)
    {
        // Arrange
        var utf8 = Encoding.UTF8.GetBytes($"\"{path}\"");
        utf8[^2] = 0xFF;

        // Act
        var decoded = Record.Exception(() => TestFactory.ReadValue<FieldMaskReader, FieldMask>(utf8));

        // Assert
        decoded.Should().NotBeNull();
    }
}
