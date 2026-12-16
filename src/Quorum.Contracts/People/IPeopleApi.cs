using Quorum.Contracts.Common;
using Refit;

namespace Quorum.Contracts.People;

/// <summary>
/// API of the People module (routes under /api/people): directory, person card, costs, external accounts, org chart, avatar and own profile.
/// </summary>
[QuorumApi]
public interface IPeopleApi
{
	[Get("/api/people")]
	Task<PagedResult<PersonListItemDto>> ListAsync([Query] PersonQuery query, CancellationToken cancellationToken = default);

	[Get("/api/people/{id}")]
	Task<PersonDto> GetAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/people")]
	Task<PersonDto> CreateAsync([Body] SavePersonRequest request, CancellationToken cancellationToken = default);

	[Put("/api/people/{id}")]
	Task<PersonDto> UpdateAsync(Guid id, [Body] SavePersonRequest request, CancellationToken cancellationToken = default);

	[Get("/api/people/{id}/assignments")]
	Task<IReadOnlyList<PersonAssignmentDto>> AssignmentsAsync(Guid id, CancellationToken cancellationToken = default);

	[Get("/api/people/{id}/cost-rates")]
	Task<IReadOnlyList<PersonCostRateDto>> CostRatesAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/people/{id}/cost-rates")]
	Task<PersonCostRateDto> AddCostRateAsync(Guid id, [Body] SaveCostRateRequest request, CancellationToken cancellationToken = default);

	[Put("/api/people/{id}/cost-rates/{rateId}")]
	Task<PersonCostRateDto> UpdateCostRateAsync(Guid id, Guid rateId, [Body] SaveCostRateRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/people/{id}/cost-rates/{rateId}")]
	Task DeleteCostRateAsync(Guid id, Guid rateId, CancellationToken cancellationToken = default);

	[Post("/api/people/{id}/external-accounts")]
	Task<ExternalAccountDto> AddExternalAccountAsync(Guid id, [Body] SaveExternalAccountRequest request, CancellationToken cancellationToken = default);

	[Put("/api/people/{id}/external-accounts/{accountId}")]
	Task<ExternalAccountDto> UpdateExternalAccountAsync(Guid id, Guid accountId, [Body] SaveExternalAccountRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/people/{id}/external-accounts/{accountId}")]
	Task DeleteExternalAccountAsync(Guid id, Guid accountId, CancellationToken cancellationToken = default);

	[Get("/api/people/org-chart")]
	Task<IReadOnlyList<OrgChartNodeDto>> OrgChartAsync(CancellationToken cancellationToken = default);

	/// <summary>Empty <see cref="AvatarDto.Base64"/> when the person has no avatar.</summary>
	[Get("/api/people/{id}/avatar")]
	Task<AvatarDto> GetAvatarAsync(Guid id, CancellationToken cancellationToken = default);

	[Put("/api/people/{id}/avatar")]
	Task SetAvatarAsync(Guid id, [Body] AvatarDto request, CancellationToken cancellationToken = default);

	[Delete("/api/people/{id}/avatar")]
	Task DeleteAvatarAsync(Guid id, CancellationToken cancellationToken = default);

	[Get("/api/people/profile")]
	Task<ProfileDto> ProfileAsync(CancellationToken cancellationToken = default);

	[Put("/api/people/profile")]
	Task<ProfileDto> UpdateProfileAsync([Body] UpdateProfileRequest request, CancellationToken cancellationToken = default);

	[Get("/api/people/profile/avatar")]
	Task<AvatarDto> GetProfileAvatarAsync(CancellationToken cancellationToken = default);

	[Put("/api/people/profile/avatar")]
	Task SetProfileAvatarAsync([Body] AvatarDto request, CancellationToken cancellationToken = default);

	[Delete("/api/people/profile/avatar")]
	Task DeleteProfileAvatarAsync(CancellationToken cancellationToken = default);
}

/// <summary>Catalogs and teams of the People module (/api/people/job-roles, /seniorities, /teams).</summary>
[QuorumApi]
public interface IOrganizationCatalogsApi
{
	[Get("/api/people/job-roles")]
	Task<IReadOnlyList<JobRoleDto>> JobRolesAsync(CancellationToken cancellationToken = default);

	[Post("/api/people/job-roles")]
	Task<JobRoleDto> CreateJobRoleAsync([Body] SaveJobRoleRequest request, CancellationToken cancellationToken = default);

	[Put("/api/people/job-roles/{id}")]
	Task<JobRoleDto> UpdateJobRoleAsync(Guid id, [Body] SaveJobRoleRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/people/job-roles/{id}")]
	Task DeleteJobRoleAsync(Guid id, CancellationToken cancellationToken = default);

	[Get("/api/people/seniorities")]
	Task<IReadOnlyList<SeniorityDto>> SenioritiesAsync(CancellationToken cancellationToken = default);

	[Post("/api/people/seniorities")]
	Task<SeniorityDto> CreateSeniorityAsync([Body] SaveSeniorityRequest request, CancellationToken cancellationToken = default);

	[Put("/api/people/seniorities/{id}")]
	Task<SeniorityDto> UpdateSeniorityAsync(Guid id, [Body] SaveSeniorityRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/people/seniorities/{id}")]
	Task DeleteSeniorityAsync(Guid id, CancellationToken cancellationToken = default);

	[Get("/api/people/teams")]
	Task<IReadOnlyList<TeamListItemDto>> TeamsAsync([Query] bool includeInactive = false, CancellationToken cancellationToken = default);

	[Get("/api/people/teams/{id}")]
	Task<TeamDto> GetTeamAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/people/teams")]
	Task<TeamDto> CreateTeamAsync([Body] SaveTeamRequest request, CancellationToken cancellationToken = default);

	[Put("/api/people/teams/{id}")]
	Task<TeamDto> UpdateTeamAsync(Guid id, [Body] SaveTeamRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/people/teams/{id}")]
	Task DeleteTeamAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/people/teams/{id}/members")]
	Task<TeamMemberDto> AddMemberAsync(Guid id, [Body] SaveTeamMemberRequest request, CancellationToken cancellationToken = default);

	[Put("/api/people/teams/{id}/members/{memberId}")]
	Task<TeamMemberDto> UpdateMemberAsync(Guid id, Guid memberId, [Body] SaveTeamMemberRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/people/teams/{id}/members/{memberId}")]
	Task DeleteMemberAsync(Guid id, Guid memberId, CancellationToken cancellationToken = default);
}
