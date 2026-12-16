using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Quorum.Testing;
using Quorum.UiE2E.Infraestructura;
using static Microsoft.Playwright.Assertions;

namespace Quorum.UiE2E.Shell;

[Collection(UiCollection.Name)]
public class ShellTests(UiFixture fixture)
{
	private static async Task IngresarAsync(IPage page, string user, string password)
	{
		await page.GotoAsync("/login");
		await page.Locator("#usuario").FillAsync(user);
		await page.Locator("#contrasena").FillAsync(password);
		await page.GetByTestId("login-ingresar").ClickAsync();
	}

	[Fact]
	public async Task Sin_sesion_redirige_al_login_y_rechaza_credenciales_invalidas()
	{
		var page = await fixture.NewPageAsync();
		await page.GotoAsync("/proyectos");
		await Expect(page).ToHaveURLAsync(new Regex("/login"));

		await IngresarAsync(page, "admin", "no-es-la-clave1");
		await Expect(page.GetByTestId("login-error")).ToBeVisibleAsync();
	}

	[Fact]
	public async Task El_admin_entra_cambia_la_contrasena_inicial_y_navega_el_shell()
	{
		var userName = TestData.Unique("ui");
		await fixture.Api.WithDbAsync(async db =>
		{
			var user = await TestData.UserAsync(db, userName, roles: Quorum.Contracts.Seguridad.QuorumPermissions.Roles.Administrador);
			user.DisplayName = "Ana Interfaz";
			user.MustChangePassword = true;
			await db.SaveChangesAsync();
		});

		var page = await fixture.NewPageAsync();
		await IngresarAsync(page, userName, TestData.DefaultPassword);

		// Con contraseña inicial el shell lleva al cambio obligatorio.
		await Expect(page).ToHaveURLAsync(new Regex("/cambiar-contrasena"));
		await page.Locator("#actual").FillAsync(TestData.DefaultPassword);
		await page.Locator("#nueva").FillAsync("Interfaz2026x");
		await page.Locator("#repetir").FillAsync("Interfaz2026x");
		await page.GetByTestId("cambiar-guardar").ClickAsync();

		// Inicio con el menú completo del administrador.
		await Expect(page).ToHaveURLAsync(new Regex("/$"));
		var menu = page.Locator("nav.q-nav");
		await Expect(menu.Locator("a[href='/proyectos']")).ToBeVisibleAsync();
		await Expect(menu.Locator("a[href='/horas']")).ToBeVisibleAsync();
		await Expect(page.GetByTestId("avatar")).ToHaveTextAsync("AI");

		// Un módulo todavía en construcción.
		await menu.Locator("a[href='/proyectos']").ClickAsync();
		await Expect(page).ToHaveURLAsync(new Regex("/proyectos$"));
		await Expect(page.Locator(".q-topbar-title")).ToContainTextAsync("Proyectos");

		// Campana de notificaciones.
		await page.GetByTestId("campana").ClickAsync();
		await Expect(page.Locator(".q-notif-popover")).ToBeVisibleAsync();
		await page.GetByTestId("campana").ClickAsync();

		// Menú del avatar.
		await page.GetByTestId("avatar").ClickAsync();
		await Expect(page.GetByText("Ana Interfaz")).ToBeVisibleAsync();
		await page.GetByTestId("avatar").ClickAsync();

		// Configuración > Usuarios (grupo desplegable del menú).
		await menu.GetByRole(AriaRole.Button, new() { Name = "Configuración" }).ClickAsync();
		await menu.Locator("a[href='/configuracion/usuarios']").ClickAsync();
		await Expect(page.Locator(".q-topbar-title")).ToContainTextAsync("Usuarios");
		await page.GetByPlaceholder("Buscar por usuario, nombre o correo").FillAsync(userName);
		await Expect(page.GetByRole(AriaRole.Cell, new() { Name = userName, Exact = true })).ToBeVisibleAsync();
	}

	[Fact]
	public async Task Un_colaborador_no_ve_la_configuracion_en_el_menu()
	{
		var user = await fixture.Api.WithDbAsync(db => TestData.UserAsync(db, roles: Quorum.Contracts.Seguridad.QuorumPermissions.Roles.Colaborador));
		var page = await fixture.NewPageAsync();
		await IngresarAsync(page, user.UserName, TestData.DefaultPassword);
		await Expect(page).ToHaveURLAsync(new Regex("/$"));
		var menu = page.Locator("nav.q-nav");
		await Expect(menu.Locator("a[href='/horas']")).ToBeVisibleAsync();
		await Expect(menu.GetByText("Configuración")).ToHaveCountAsync(0);
		await Expect(menu.Locator("a[href='/clientes']")).ToHaveCountAsync(0);
	}

	[Fact]
	public async Task Recargar_la_pagina_con_sesion_vuelve_a_la_misma_pantalla()
	{
		var user = await fixture.Api.WithDbAsync(db => TestData.UserAsync(db, roles: Quorum.Contracts.Seguridad.QuorumPermissions.Roles.Colaborador));
		var page = await fixture.NewPageAsync();
		var console = new List<string>();
		page.Console += (_, m) => console.Add($"{m.Type}: {m.Text}");
		await IngresarAsync(page, user.UserName, TestData.DefaultPassword);
		await Expect(page).ToHaveURLAsync(new Regex("/$"));
		await Expect(page.Locator("nav.q-nav")).ToBeVisibleAsync();

		await page.Locator("nav.q-nav a[href='/horas']").ClickAsync();
		await Expect(page).ToHaveURLAsync(new Regex("/horas$"));
		await Expect(page.Locator(".q-topbar-title")).ToBeVisibleAsync();

		// F5: la licencia vuelve a validarse (shell de Bassline) y la app aparece en la misma página, con la sesión.
		await page.ReloadAsync();
		try
		{
			await Expect(page).ToHaveURLAsync(new Regex("/horas$"));
			await Expect(page.Locator("nav.q-nav")).ToBeVisibleAsync();
			await Expect(page.Locator(".q-topbar-title")).ToBeVisibleAsync();
		}
		catch (PlaywrightException)
		{
			Console.WriteLine(string.Join(Environment.NewLine, console));
			Console.WriteLine(await page.ContentAsync());
			throw;
		}

		// Recarga en el inicio.
		await page.GotoAsync("/");
		await Expect(page.Locator("nav.q-nav")).ToBeVisibleAsync();
		await page.ReloadAsync();
		await Expect(page.Locator("nav.q-nav")).ToBeVisibleAsync();
		await Expect(page).ToHaveURLAsync(new Regex("/$"));
	}
}
