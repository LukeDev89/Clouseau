namespace Quorum.Services.Ausencias;

/// <summary>
/// Argentine national holidays bundled with Quorum for the "import next year" action. Movable holidays are already moved according to
/// Law 27.399 (Tuesday/Wednesday to the previous Monday, Thursday/Friday to the next Monday). Tourist bridge days are only included when they
/// were already decreed (2026); later ones are added by hand once published.
/// </summary>
public static class ArgentineHolidays
{
	public static readonly IReadOnlyList<(DateOnly Date, string Name)> All =
	[
		(new(2026, 1, 1), "Año Nuevo"),
		(new(2026, 2, 16), "Carnaval"),
		(new(2026, 2, 17), "Carnaval"),
		(new(2026, 3, 23), "Feriado puente turístico"),
		(new(2026, 3, 24), "Día Nacional de la Memoria por la Verdad y la Justicia"),
		(new(2026, 4, 2), "Día del Veterano y de los Caídos en la Guerra de Malvinas"),
		(new(2026, 4, 3), "Viernes Santo"),
		(new(2026, 5, 1), "Día del Trabajador"),
		(new(2026, 5, 25), "Día de la Revolución de Mayo"),
		(new(2026, 6, 15), "Paso a la Inmortalidad del General Martín Miguel de Güemes"),
		(new(2026, 6, 20), "Paso a la Inmortalidad del General Manuel Belgrano"),
		(new(2026, 7, 9), "Día de la Independencia"),
		(new(2026, 7, 10), "Feriado puente turístico"),
		(new(2026, 8, 17), "Paso a la Inmortalidad del General José de San Martín"),
		(new(2026, 10, 12), "Día del Respeto a la Diversidad Cultural"),
		(new(2026, 11, 23), "Día de la Soberanía Nacional"),
		(new(2026, 12, 7), "Feriado puente turístico"),
		(new(2026, 12, 8), "Inmaculada Concepción de María"),
		(new(2026, 12, 25), "Navidad"),

		(new(2027, 1, 1), "Año Nuevo"),
		(new(2027, 2, 8), "Carnaval"),
		(new(2027, 2, 9), "Carnaval"),
		(new(2027, 3, 24), "Día Nacional de la Memoria por la Verdad y la Justicia"),
		(new(2027, 3, 26), "Viernes Santo"),
		(new(2027, 4, 2), "Día del Veterano y de los Caídos en la Guerra de Malvinas"),
		(new(2027, 5, 1), "Día del Trabajador"),
		(new(2027, 5, 25), "Día de la Revolución de Mayo"),
		(new(2027, 6, 20), "Paso a la Inmortalidad del General Manuel Belgrano"),
		(new(2027, 6, 21), "Paso a la Inmortalidad del General Martín Miguel de Güemes"),
		(new(2027, 7, 9), "Día de la Independencia"),
		(new(2027, 8, 16), "Paso a la Inmortalidad del General José de San Martín"),
		(new(2027, 10, 11), "Día del Respeto a la Diversidad Cultural"),
		(new(2027, 11, 20), "Día de la Soberanía Nacional"),
		(new(2027, 12, 8), "Inmaculada Concepción de María"),
		(new(2027, 12, 25), "Navidad"),

		(new(2028, 1, 1), "Año Nuevo"),
		(new(2028, 2, 28), "Carnaval"),
		(new(2028, 2, 29), "Carnaval"),
		(new(2028, 3, 24), "Día Nacional de la Memoria por la Verdad y la Justicia"),
		(new(2028, 4, 2), "Día del Veterano y de los Caídos en la Guerra de Malvinas"),
		(new(2028, 4, 14), "Viernes Santo"),
		(new(2028, 5, 1), "Día del Trabajador"),
		(new(2028, 5, 25), "Día de la Revolución de Mayo"),
		(new(2028, 6, 17), "Paso a la Inmortalidad del General Martín Miguel de Güemes"),
		(new(2028, 6, 20), "Paso a la Inmortalidad del General Manuel Belgrano"),
		(new(2028, 7, 9), "Día de la Independencia"),
		(new(2028, 8, 21), "Paso a la Inmortalidad del General José de San Martín"),
		(new(2028, 10, 16), "Día del Respeto a la Diversidad Cultural"),
		(new(2028, 11, 20), "Día de la Soberanía Nacional"),
		(new(2028, 12, 8), "Inmaculada Concepción de María"),
		(new(2028, 12, 25), "Navidad"),
	];

	public static IReadOnlyList<int> Years { get; } = All.Select(h => h.Date.Year).Distinct().Order().ToList();

	public static IEnumerable<(DateOnly Date, string Name)> ForYear(int year) => All.Where(h => h.Date.Year == year);
}
