using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Quorum.Model.Comun;

namespace Quorum.Persistence.Context;

/// <summary>Completa CreatedAt/By y UpdatedAt/By de las entidades <see cref="IAuditable"/> con el reloj inyectado y el usuario del pedido.</summary>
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
					// Lo creado no se reescribe aunque venga en el objeto modificado.
					entry.Property(e => e.CreatedAt).IsModified = false;
					entry.Property(e => e.CreatedBy).IsModified = false;
					break;
			}
		}
	}
}
