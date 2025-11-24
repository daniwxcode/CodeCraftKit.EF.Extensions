using CodeCraftKit.EF.Extensions;
using CodeCraftKit.EF.Extensions.Tests.Models;
using Microsoft.EntityFrameworkCore;
using CodeCraftKit.EF.Extensions.Interceptors;
using System.Reflection;

namespace CodeCraftKit.EF.Extensions.Tests;

public class TestDbContext : DbContext
{
    public DbSet<SampleEntity> Samples => Set<SampleEntity>();
    public DbSet<ImmutableTableEntity> ImmutableTables => Set<ImmutableTableEntity>();
    public DbSet<ProtectedColumnEntity> ProtectedColumns => Set<ProtectedColumnEntity>();

    public TestDbContext(DbContextOptions<TestDbContext> options) : base(options) { }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.AddInterceptors(new ImmutableSaveChangesInterceptor());
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyAll();
        base.OnModelCreating(modelBuilder);
    }

    public void ApplyProtectionTriggers()
    {
        foreach (var entityType in Model.GetEntityTypes())
        {
            var clr = entityType.ClrType;
            if (clr == null) continue;
            bool protect = clr.GetCustomAttribute<CodeCraftKit.EF.Extensions.Annotations.ImmutableEntityAttribute>(false) != null
                        || clr.GetCustomAttribute<CodeCraftKit.EF.Extensions.Annotations.ProtectedTableAttribute>(false) != null;
            if (!protect) continue;
            var table = entityType.GetTableName();
            if (string.IsNullOrWhiteSpace(table)) continue;
            var sqlUpdate = $"CREATE TRIGGER IF NOT EXISTS trg_no_update_{table} BEFORE UPDATE ON {table} BEGIN SELECT RAISE(FAIL, 'Protected entity {table} update not allowed'); END;";
            var sqlDelete = $"CREATE TRIGGER IF NOT EXISTS trg_no_delete_{table} BEFORE DELETE ON {table} BEGIN SELECT RAISE(FAIL, 'Protected entity {table} delete not allowed'); END;";
            Database.ExecuteSqlRaw(sqlUpdate);
            Database.ExecuteSqlRaw(sqlDelete);
        }
    }
}
