using System.Globalization;
using System.Reflection;
using System.Resources;
using Quorum.Contracts.Errors;
using Quorum.Contracts.Resources;
using Quorum.Services.Absences;
using Quorum.Services.Common;

namespace Quorum.UnitTests.Common;

/// <summary>Every error code has its text in Spanish and English, and the texts follow the culture of the thread.</summary>
public class ErrorCatalogTests
{
	private static readonly CultureInfo Spanish = new("es-AR");
	private static readonly CultureInfo English = new("en-US");

	public static TheoryData<string> Codes()
	{
		var data = new TheoryData<string>();
		foreach (var code in AllCodes())
			data.Add(code);
		return data;
	}

	[Theory]
	[MemberData(nameof(Codes))]
	public void Every_error_code_has_a_spanish_and_an_english_text(string code)
	{
		var resources = new ResourceManager(typeof(ErrorMessages));
		var spanish = resources.GetResourceSet(CultureInfo.InvariantCulture, createIfNotExists: true, tryParents: false)!.GetString(code);
		var english = resources.GetResourceSet(English.Parent, createIfNotExists: true, tryParents: false)!.GetString(code);
		Assert.False(string.IsNullOrWhiteSpace(spanish), $"{code} has no Spanish text");
		Assert.False(string.IsNullOrWhiteSpace(english), $"{code} has no English text");
	}

	[Fact]
	public void The_text_follows_the_ui_culture_and_formats_the_args() =>
		InCulture(English, () =>
		{
			Assert.Equal("This type allows up to 5 consecutive days.", ErrorTexts.Format(ErrorCodes.Absences.MaxConsecutiveDaysExceeded, 5));
			InCulture(Spanish, () => Assert.Equal("Este tipo permite hasta 5 días seguidos.", ErrorTexts.Format(ErrorCodes.Absences.MaxConsecutiveDaysExceeded, 5)));
		});

	[Fact]
	public void An_unknown_code_is_returned_as_is() => Assert.Equal("nope.unknown", ErrorTexts.Format("nope.unknown"));

	[Fact]
	public void The_exception_message_is_the_text_of_the_code_in_the_current_culture()
	{
		var ex = new QuorumException(ErrorCodes.Auth.Locked, 423, 15);
		InCulture(English, () => Assert.Equal("User locked after failed attempts. Try again in 15 minutes.", ex.Message));
		InCulture(Spanish, () => Assert.Equal("Usuario bloqueado por intentos fallidos. Probá de nuevo en 15 minutos.", ex.Message));
	}

	[Fact]
	public void Validation_messages_are_localized_when_validating_not_when_building_the_validator()
	{
		var validator = new CreateAbsenceRequestValidator();
		var request = new Quorum.Contracts.Absences.CreateAbsenceRequest { StartDate = new DateOnly(2026, 7, 13), EndDate = new DateOnly(2026, 7, 13) };
		InCulture(English, () => Assert.Contains("Choose the absence type.", validator.Validate(request).Errors.Select(e => e.ErrorMessage)));
		InCulture(Spanish, () => Assert.Contains("Elegí el tipo de ausencia.", validator.Validate(request).Errors.Select(e => e.ErrorMessage)));
	}

	private static IEnumerable<string> AllCodes() =>
		typeof(ErrorCodes).GetNestedTypes().Prepend(typeof(ErrorCodes))
			.SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static))
			.Where(f => f.IsLiteral && f.FieldType == typeof(string))
			.Select(f => (string)f.GetRawConstantValue()!)
			.Distinct();

	private static void InCulture(CultureInfo culture, Action action)
	{
		var (current, currentUi) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
		CultureInfo.CurrentCulture = culture;
		CultureInfo.CurrentUICulture = culture;
		try
		{
			action();
		}
		finally
		{
			CultureInfo.CurrentCulture = current;
			CultureInfo.CurrentUICulture = currentUi;
		}
	}
}
