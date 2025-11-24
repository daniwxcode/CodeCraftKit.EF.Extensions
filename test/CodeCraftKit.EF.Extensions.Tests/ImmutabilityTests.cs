using System.Linq;
using CodeCraftKit.EF.Extensions.Tests.Models;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CodeCraftKit.EF.Extensions.Tests;

public class ImmutabilityTests
{
    private TestDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<TestDbContext>()
            .UseSqlite("DataSource=:memory:")
            .Options;
        var ctx = new TestDbContext(options);
        ctx.Database.OpenConnection();
        ctx.Database.EnsureCreated();
        ctx.ApplyProtectionTriggers();
        return ctx;
    }

    [Fact]
    public void ImmutableEntity_Prevents_Update_And_Delete()
    {
        using var ctx = CreateContext();
        ctx.ImmutableTables.Add(new ImmutableTableEntity { Name = "v1" });
        ctx.SaveChanges();

        var e = ctx.ImmutableTables.Single();
        e.Name = "v2";
        Assert.Throws<InvalidOperationException>(() => ctx.SaveChanges());

        Assert.Throws<InvalidOperationException>(() => {
            ctx.ImmutableTables.Remove(e);
            ctx.SaveChanges();
        });
    }

    [Fact]
    public void ProtectedTable_Triggers_Block_Direct_Updates()
    {
        using var ctx = CreateContext();
        // Protéger la table Samples par attribut ProtectedTable
        // Simuler en ajoutant l'annotation via API (si pas d'attribut sur SampleEntity)
        var entityType = ctx.Model.FindEntityType(typeof(SampleEntity))!;
        var table = entityType.GetTableName();
        Assert.NotNull(table);
        ctx.Database.ExecuteSqlRaw($"CREATE TRIGGER IF NOT EXISTS trg_no_update_{table} BEFORE UPDATE ON {table} BEGIN SELECT RAISE(FAIL, 'Protected entity {table} update not allowed'); END;");

        ctx.Samples.Add(new SampleEntity { Name = "X" });
        ctx.SaveChanges();

        // Tentative d'update direct SQL
        Assert.Throws<DbUpdateException>(() =>
            ctx.Database.ExecuteSqlRaw($"UPDATE {table} SET Name='Y' WHERE Name='X'")
        );
    }

    [Fact]
    public void ProtectedColumn_Prevents_Update_After_Insert()
    {
        using var ctx = CreateContext();
        ctx.ProtectedColumns.Add(new ProtectedColumnEntity { Code = "A1", Description = "desc" });
        ctx.SaveChanges();

        var e = ctx.ProtectedColumns.Single();
        e.Code = "A2";
        Assert.Throws<InvalidOperationException>(() => ctx.SaveChanges());
    }
}
