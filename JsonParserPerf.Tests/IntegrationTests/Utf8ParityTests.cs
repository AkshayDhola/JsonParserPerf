using JsonParserPerf.ProtobufDataModels;

namespace JsonParserPerf.Tests.IntegrationTests;

public class Utf8ParityTests
{
    [Theory]
    [MemberData(nameof(TestFactory.Utf8StringValues), MemberType = typeof(TestFactory))]
    public void Deserialize_StringValue_ShouldMatchGoogleParser(string value)
    {
        // Arrange
        var json = $$"""{"stringField":{{TestFactory.Quote(value)}}}""";
        var expected = TestFactory.GoogleParser.Parse<ScalarTypes>(json);
        var options = TestFactory.SerializerOptions();

        // Act
        var decoded = TestFactory.DeserializeUtf8<ScalarTypes>(json, options);

        // Assert
        decoded.Should().Be(expected);
    }

    [Theory]
    [InlineData("kéy")]
    [InlineData("1234567890123456")]
    [InlineData("🙂")]
    public void Deserialize_NonAsciiMapKey_ShouldMatchGoogleParser(string key)
    {
        // Arrange
        var json = """{"stringKeyMap":{""" + TestFactory.Quote(key) + """:"v"}}""";
        var expected = TestFactory.GoogleParser.Parse<MapKeyTypes>(json);

        // Act
        var decoded = TestFactory.DeserializeUtf8<MapKeyTypes>(json);

        // Assert
        decoded.Should().Be(expected);
        decoded!.StringKeyMap.Should().ContainSingle().Which.Key.Should().Be(key);
    }
}
