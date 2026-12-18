using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Quorum.Contracts.Communication;
using Quorum.Contracts.Security;
using Quorum.IntegrationTests.Infrastructure;
using Quorum.Model.Communication;
using Quorum.Model.Settings;
using Quorum.Services.Communication;
using Quorum.Testing;

namespace Quorum.IntegrationTests.Communication;

[Collection(ApiCollection.Name)]
public class NotificationPreferenceTests(ApiFixture fixture)
{
	private readonly QuorumApiFactory _api = fixture.Api;

	[Fact]
	public async Task Preferences_list_the_wall_kinds_with_defaults_and_are_saved()
	{
		var user = await WallTestKit.UserAsync(_api);
		var prefs = (await user.Client.GetFromJsonAsync<NotificationPreferencesDto>("/api/communication/preferences"))!;
		Assert.False(prefs.DailyDigest);
		foreach (var kind in WallNotificationKinds.All)
			Assert.Contains(prefs.Items, p => p.Kind == kind && p.InApp && !p.Email);

		prefs.Items = prefs.Items.Select(p => p.Kind == WallNotificationKinds.Mention ? p with { InApp = false, Email = true } : p).ToList();
		prefs.DailyDigest = true;
		var saved = (await (await user.Client.PutAsJsonAsync("/api/communication/preferences", prefs)).Content.ReadFromJsonAsync<NotificationPreferencesDto>())!;
		Assert.True(saved.DailyDigest);
		Assert.Contains(saved.Items, p => p.Kind == WallNotificationKinds.Mention && !p.InApp && p.Email);
		Assert.DoesNotContain(saved.Items, p => p.Kind == WallNotificationKinds.DailyDigest);
	}

	[Fact]
	public async Task Turning_off_in_app_mentions_stops_them_and_email_queues_a_mail()
	{
		var author = await WallTestKit.UserAsync(_api, QuorumPermissions.Roles.HumanResources);
		var quiet = await WallTestKit.UserAsync(_api);
		await quiet.Client.PutAsJsonAsync("/api/communication/preferences", new NotificationPreferencesDto
		{
			Items = [new NotificationPreferenceDto(WallNotificationKinds.Mention, false, true)],
		});
		var general = await WallTestKit.ChannelIdAsync(_api, ChannelKind.Announcements);
		await WallTestKit.PostAsync(author.Client, general, $"Che @{quiet.User.UserName}, ¿lo viste?");

		Assert.Empty(await WallTestKit.NotificationsAsync(_api, quiet.User.Id, WallNotificationKinds.Mention));
		var mail = await _api.WithDbAsync(db => db.Set<MailOutbox>().AsNoTracking().Where(m => m.To == quiet.User.Email).ToListAsync());
		Assert.Contains(mail, m => m.Category == WallNotificationKinds.Mention && m.Subject.Contains("te mencionó"));
	}

	[Fact]
	public async Task Daily_digest_sends_unread_mentions_once_per_day()
	{
		var author = await WallTestKit.UserAsync(_api, QuorumPermissions.Roles.HumanResources);
		var reader = await WallTestKit.UserAsync(_api);
		await reader.Client.PutAsJsonAsync("/api/communication/preferences", new NotificationPreferencesDto { DailyDigest = true });
		var general = await WallTestKit.ChannelIdAsync(_api, ChannelKind.Announcements);
		await WallTestKit.PostAsync(author.Client, general, $"@{reader.User.UserName} necesito tu opinión sobre el **presupuesto**");

		// The digest goes out from 8 (company time zone): move the clock to a moment of the same local day after that hour.
		var original = _api.Clock.GetUtcNow();
		var zone = DigestSchedule.TimeZone(await _api.WithDbAsync(db => db.Set<CompanyProfile>().Select(c => c.Timezone).FirstAsync()));
		var local = TimeZoneInfo.ConvertTime(original, zone);
		var target = local.Hour >= 9 ? original.AddMinutes(1) : new DateTimeOffset(local.Year, local.Month, local.Day, 9, 0, 0, local.Offset).ToUniversalTime();
		_api.Clock.Set(target);
		try
		{
			await using (var scope = _api.Services.CreateAsyncScope())
				await scope.ServiceProvider.GetRequiredService<IDailyDigestService>().SendDueAsync();
			await using (var scope = _api.Services.CreateAsyncScope())
				await scope.ServiceProvider.GetRequiredService<IDailyDigestService>().SendDueAsync();
		}
		finally
		{
			_api.Clock.Set(original);
		}

		var mail = await _api.WithDbAsync(db => db.Set<MailOutbox>().AsNoTracking().Where(m => m.To == reader.User.Email && m.Category == WallNotificationKinds.DailyDigest).ToListAsync());
		var digest = Assert.Single(mail);
		Assert.Contains("Menciones", digest.HtmlBody);
		Assert.Contains("necesito tu opini", digest.HtmlBody);
		Assert.DoesNotContain("**", digest.HtmlBody);
	}
}
