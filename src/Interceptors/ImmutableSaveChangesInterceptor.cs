using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using CodeCraftKit.EF.Extensions.Annotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CodeCraftKit.EF.Extensions.Interceptors;

public sealed class ImmutableSaveChangesInterceptor : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
        => Handle(eventData);    

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        => new(Handle(eventData));

    private static InterceptionResult<int> Handle(DbContextEventData eventData)
    {
        var ctx = eventData.Context;
        if (ctx == null) return default;

        foreach (var entry in ctx.ChangeTracker.Entries())
        {
            var clr = entry.Entity.GetType();
            bool entityImmutable = clr.GetCustomAttribute<ImmutableEntityAttribute>(false) != null;

            if (entityImmutable && (entry.State == EntityState.Modified || entry.State == EntityState.Deleted))
            {
                throw new InvalidOperationException($"Modification interdite sur {clr.Name} (ImmutableEntity)");
            }

            if (entry.State == EntityState.Modified)
            {
                foreach (var prop in clr.GetProperties(BindingFlags.Instance | BindingFlags.Public))
                {
                    if (prop.GetCustomAttribute<ImmutableAttribute>(false) == null) continue;
                    var efProp = entry.Property(prop.Name);
                    if (efProp != null && efProp.IsModified)
                        throw new InvalidOperationException($"La propriété immuable {clr.Name}.{prop.Name} ne peut pas être modifiée");
                }
            }
        }
        return default;
    }
}
