using Quorum.Contracts.Security;

namespace Quorum.UnitTests.Security;

public class UserNameSuggestionTests
{
	[Theory]
	[InlineData("Lara", "Gómez", "lara.gomez")]
	[InlineData("María José", "Peña Núñez", "maria.jose.pena.nunez")]
	[InlineData("  Ana ", "D'Angelo", "ana.dangelo")]
	[InlineData("Jürgen", "", "jurgen")]
	public void Suggests_first_dot_last_without_accents(string first, string last, string expected)
	{
		Assert.Equal(expected, UserNameSuggestion.From(first, last));
	}

	[Fact]
	public void The_suggestion_is_a_valid_user_name()
	{
		Assert.Matches("^[A-Za-z0-9._@-]+$", UserNameSuggestion.From("Íñigo", "O'Brien-Smith"));
	}
}
