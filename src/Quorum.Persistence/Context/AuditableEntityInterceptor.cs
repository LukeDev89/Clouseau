using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Quorum.Model.Common;

namespace Quorum.Persistence.Context;

/// <summary>Fills CreatedAt/By and UpdatedAt/By of <see cref="IAuditable"/> entities with the injected clock and the request user.</summary>
public sealed class AuditableEntityInterceptor(TimeProvider clock, ICurrentUser currentUser) : SaveChangesInterceptor
{
	public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
	{
		Stamp(eventData.Context);
		return base.SavingChanges(eventData, result);
	}

	public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
	{
		Stamp(eventData.Context);
		return base.SavingChangesAsync(eventData, result, cancellationToken);
	}

	private void Stamp(DbContext? context)
	{
		if (context is null)
			return;
		var now = clock.GetUtcNow();
		var user = currentUser.UserId;
		foreach (var entry in context.ChangeTracker.Entries<IAuditable>())
		{
			switch (entry.State)
			{
				case EntityState.Added:
					if (entry.Entity.CreatedAt == default)
						entry.Entity.CreatedAt = now;
					entry.Entity.CreatedBy ??= user;
					break;
				case EntityState.Modified:
					entry.Entity.UpdatedAt = now;
					entry.Entity.UpdatedBy = user;
					// Creation data is not rewritten even if it comes in the updated object.
					entry.Property(e => e.CreatedAt).IsModified = false;
					entry.Property(e => e.CreatedBy).IsModified = false;
					break;
			}
		}
	}
}
