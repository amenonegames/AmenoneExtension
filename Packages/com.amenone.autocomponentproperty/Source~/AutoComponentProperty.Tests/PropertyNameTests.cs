using Xunit;

namespace Amenone.AutoComponentProperty.Tests
{
    public sealed class PropertyNameTests
    {
        [Theory]
        [InlineData("_rigidbody", "Rigidbody")]
        [InlineData("_optionText", "OptionText")]
        [InlineData("m_foo", "M_foo")]
        [InlineData("foo", "Foo")]
        [InlineData("__foo", "Foo")]
        [InlineData("_Foo", "Foo")]
        [InlineData("_foo_bar", "Foo_bar")]
        [InlineData("_x1", "X1")]
        public void From_FieldName_ShouldDropLeadingUnderscoresAndCapitalize(string fieldName, string expected) =>
            Assert.Equal(expected, PropertyNames.From(fieldName));

        [Theory]
        [InlineData("_")]
        [InlineData("___")]
        [InlineData("_1st")]
        public void From_NoLetterAfterUnderscores_ShouldGiveNoName(string fieldName) =>
            Assert.Null(PropertyNames.From(fieldName));

        [Theory]
        [InlineData("_camelCase")]
        [InlineData("camelCase")]
        [InlineData("_rigidbody")]
        [InlineData("_optionText")]
        [InlineData("m_foo")]
        [InlineData("_a")]
        public void From_OrdinaryNames_ShouldMatchPreviousVersion(string fieldName) =>
            Assert.Equal(PreviousVersionRule(fieldName), PropertyNames.From(fieldName));

        [Fact]
        public void From_UnderscoreThenUppercase_ShouldKeepTheWholeName()
        {
            Assert.Equal("Foo", PropertyNames.From("_Foo"));
            Assert.Equal("Oo", PreviousVersionRule("_Foo"));
        }

        // The documented rule of the previous version: capitalize the first lowercase letter and drop what precedes it.
        private static string PreviousVersionRule(string fieldName)
        {
            for (var i = 0; i < fieldName.Length; i++)
            {
                if (char.IsLower(fieldName[i]))
                {
                    return char.ToUpper(fieldName[i]) + fieldName.Substring(i + 1);
                }
            }

            return string.Empty;
        }
    }
}
