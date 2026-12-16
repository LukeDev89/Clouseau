using Quorum.Services.Common;
using Quorum.Services.Security;

namespace Quorum.UnitTests.Security;

public class PasswordPolicyTests
{
	[Theory]
	[InlineData("abcd1234", true)]
	[InlineData("abcdefgh", false)]
	[InlineData("12345678", false)]
	[InlineData("abc123", false)]
	[InlineData(null, false)]
	public void Policy_requires_length_letters_and_digits(string? password, bool valid)
	{
		Assert.Equal(valid, PasswordPolicy.IsValid(password, 8));
	}

	[Fact]
	public void Weak_password_throws_validation_error_with_code()
	{
		var ex = Assert.Throws<ValidationRuleException>(() => PasswordPolicy.Ensure("corta", 8));
		Assert.Equal("auth.weakPassword", ex.Code);
	}

	[Fact]
	public void Generated_passwords_meet_the_policy()
	{
		for (var i = 0; i < 50; i++)
			Assert.True(PasswordPolicy.IsValid(PasswordPolicy.Generate(), 8));
	}

	[Fact]
	public void Hash_verifies_only_the_right_password()
	{
		var hash = PasswordHasher.Hash("Secreta2026");
		Assert.True(PasswordHasher.Verify("Secreta2026", hash));
		Assert.False(PasswordHasher.Verify("secreta2026", hash));
		Assert.False(PasswordHasher.Verify("Secreta2026", null));
	}

	[Fact]
	public void Los_tokens_opacos_son_unicos_y_su_hash_es_estable()
	{
		var a = OpaqueTokens.Create();
		var b = OpaqueTokens.Create();
		Assert.NotEqual(a, b);
		Assert.Equal(OpaqueTokens.Hash(a), OpaqueTokens.Hash(a));
		Assert.NotEqual(OpaqueTokens.Hash(a), OpaqueTokens.Hash(b));
	}
}
