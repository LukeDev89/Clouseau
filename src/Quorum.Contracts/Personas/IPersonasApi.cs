using Quorum.Contracts.Comun;
using Refit;

namespace Quorum.Contracts.Personas;

/// <summary>
/// API del módulo Personas (rutas bajo /api/personas): directory, person card, costs, external accounts, org chart, avatar and own profile.
/// </summary>
[QuorumApi]
public interface IPersonasApi
{
	[Get("/api/personas")]
	Task<PagedResult<PersonListItemDto>> ListAsync([Query] PersonQuery query, CancellationToken cancellationToken = default);

	[Get("/api/personas/{id}")]
	Task<PersonDto> GetAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/personas")]
	Task<PersonDto> CreateAsync([Body] SavePersonRequest request, CancellationToken cancellationToken = default);

	[Put("/api/personas/{id}")]
	Task<PersonDto> UpdateAsync(Guid id, [Body] SavePersonRequest request, CancellationToken cancellationToken = default);

	[Get("/api/personas/{id}/assignments")]
	Task<IReadOnlyList<PersonAssignmentDto>> AssignmentsAsync(Guid id, CancellationToken cancellationToken = default);

	[Get("/api/personas/{id}/cost-rates")]
	Task<IReadOnlyList<PersonCostRateDto>> CostRatesAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/personas/{id}/cost-rates")]
	Task<PersonCostRateDto> AddCostRateAsync(Guid id, [Body] SaveCostRateRequest request, CancellationToken cancellationToken = default);

	[Put("/api/personas/{id}/cost-rates/{rateId}")]
	Task<PersonCostRateDto> UpdateCostRateAsync(Guid id, Guid rateId, [Body] SaveCostRateRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/personas/{id}/cost-rates/{rateId}")]
	Task DeleteCostRateAsync(Guid id, Guid rateId, CancellationToken cancellationToken = default);

	[Post("/api/personas/{id}/external-accounts")]
	Task<ExternalAccountDto> AddExternalAccountAsync(Guid id, [Body] SaveExternalAccountRequest request, CancellationToken cancellationToken = default);

	[Put("/api/personas/{id}/external-accounts/{accountId}")]
	Task<ExternalAccountDto> UpdateExternalAccountAsync(Guid id, Guid accountId, [Body] SaveExternalAccountRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/personas/{id}/external-accounts/{accountId}")]
	Task DeleteExternalAccountAsync(Guid id, Guid accountId, CancellationToken cancellationToken = default);

	[Get("/api/personas/org-chart")]
	Task<IReadOnlyList<OrgChartNodeDto>> OrgChartAsync(CancellationToken cancellationToken = default);

	/// <summary>Empty <see cref="AvatarDto.Base64"/> when the person has no avatar.</summary>
	[Get("/api/personas/{id}/avatar")]
	Task<AvatarDto> GetAvatarAsync(Guid id, CancellationToken cancellationToken = default);

	[Put("/api/personas/{id}/avatar")]
	Task SetAvatarAsync(Guid id, [Body] AvatarDto request, CancellationToken cancellationToken = default);

	[Delete("/api/personas/{id}/avatar")]
	Task DeleteAvatarAsync(Guid id, CancellationToken cancellationToken = default);

	[Get("/api/personas/profile")]
	Task<ProfileDto> ProfileAsync(CancellationToken cancellationToken = default);

	[Put("/api/personas/profile")]
	Task<ProfileDto> UpdateProfileAsync([Body] UpdateProfileRequest request, CancellationToken cancellationToken = default);

	[Get("/api/personas/profile/avatar")]
	Task<AvatarDto> GetProfileAvatarAsync(CancellationToken cancellationToken = default);

	[Put("/api/personas/profile/avatar")]
	Task SetProfileAvatarAsync([Body] AvatarDto request, CancellationToken cancellationToken = default);

	[Delete("/api/personas/profile/avatar")]
	Task DeleteProfileAvatarAsync(CancellationToken cancellationToken = default);
}

/// <summary>Catalogs and teams of the People module (/api/personas/job-roles, /seniorities, /teams).</summary>
[QuorumApi]
public interface IOrganizationCatalogsApi
{
	[Get("/api/personas/job-roles")]
	Task<IReadOnlyList<JobRoleDto>> JobRolesAsync(CancellationToken cancellationToken = default);

	[Post("/api/personas/job-roles")]
	Task<JobRoleDto> CreateJobRoleAsync([Body] SaveJobRoleRequest request, CancellationToken cancellationToken = default);

	[Put("/api/personas/job-roles/{id}")]
	Task<JobRoleDto> UpdateJobRoleAsync(Guid id, [Body] SaveJobRoleRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/personas/job-roles/{id}")]
	Task DeleteJobRoleAsync(Guid id, CancellationToken cancellationToken = default);

	[Get("/api/personas/seniorities")]
	Task<IReadOnlyList<SeniorityDto>> SenioritiesAsync(CancellationToken cancellationToken = default);

	[Post("/api/personas/seniorities")]
	Task<SeniorityDto> CreateSeniorityAsync([Body] SaveSeniorityRequest request, CancellationToken cancellationToken = default);

	[Put("/api/personas/seniorities/{id}")]
	Task<SeniorityDto> UpdateSeniorityAsync(Guid id, [Body] SaveSeniorityRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/personas/seniorities/{id}")]
	Task DeleteSeniorityAsync(Guid id, CancellationToken cancellationToken = default);

	[Get("/api/personas/teams")]
	Task<IReadOnlyList<TeamListItemDto>> TeamsAsync([Query] bool includeInactive = false, CancellationToken cancellationToken = default);

	[Get("/api/personas/teams/{id}")]
	Task<TeamDto> GetTeamAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/personas/teams")]
	Task<TeamDto> CreateTeamAsync([Body] SaveTeamRequest request, CancellationToken cancellationToken = default);

	[Put("/api/personas/teams/{id}")]
	Task<TeamDto> UpdateTeamAsync(Guid id, [Body] SaveTeamRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/personas/teams/{id}")]
	Task DeleteTeamAsync(Guid id, CancellationToken cancellationToken = default);

	[Post("/api/personas/teams/{id}/members")]
	Task<TeamMemberDto> AddMemberAsync(Guid id, [Body] SaveTeamMemberRequest request, CancellationToken cancellationToken = default);

	[Put("/api/personas/teams/{id}/members/{memberId}")]
	Task<TeamMemberDto> UpdateMemberAsync(Guid id, Guid memberId, [Body] SaveTeamMemberRequest request, CancellationToken cancellationToken = default);

	[Delete("/api/personas/teams/{id}/members/{memberId}")]
	Task DeleteMemberAsync(Guid id, Guid memberId, CancellationToken cancellationToken = default);
}
