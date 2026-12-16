using Quorum.Services.Comun;
using Quorum.Services.Seguridad;

namespace Quorum.UnitTests.Seguridad;

public class PasswordPolicyTests
{
	[Theory]
	[InlineData("abcd1234", true)]
	[InlineData("abcdefgh", false)]
	[InlineData("12345678", false)]
	[InlineData("abc123", false)]
	[InlineData(null, false)]
	public void La_politica_pide_largo_letras_y_numeros(string? password, bool valida)
	{
		Assert.Equal(valida, PasswordPolicy.IsValid(password, 8));
	}

	[Fact]
	public void Una_contrasena_debil_lanza_error_de_validacion_con_codigo()
	{
		var ex = Assert.Throws<ValidationRuleException>(() => PasswordPolicy.Ensure("corta", 8));
		Assert.Equal("auth.contrasenaDebil", ex.Code);
	}

	[Fact]
	public void Las_contrasenas_generadas_cumplen_la_politica()
	{
		for (var i = 0; i < 50; i++)
			Assert.True(PasswordPolicy.IsValid(PasswordPolicy.Generate(), 8));
	}

	[Fact]
	public void El_hash_verifica_solo_la_contrasena_correcta()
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
