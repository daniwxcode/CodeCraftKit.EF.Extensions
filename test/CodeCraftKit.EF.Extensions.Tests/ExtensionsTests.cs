using CodeCraftKit.EF.Extensions.Tests.Models;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using Xunit;

namespace CodeCraftKit.EF.Extensions.Tests;

public class ExtensionsTests
{
    private TestDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<TestDbContext>()
            .UseSqlite("DataSource=:memory:")
            .Options;
        var ctx = new TestDbContext(options);
        ctx.Database.OpenConnection();
        ctx.Database.EnsureCreated();
        return ctx;
    }

    [Fact]
    public void Table_And_Column_Comments_Are_Applied()
    {
        using var ctx = CreateContext();
        var entityType = ctx.Model.FindEntityType(typeof(SampleEntity))!;
        // Utiliser annotation miroir si GetComment indisponible dans modèle runtime optimisé.
        var tableComment = entityType.FindAnnotation("CodeCraftKit:EntityComment")?.Value as string;
        Assert.Equal("Sample entity table comment", tableComment);
        var nameProp = entityType.FindProperty(nameof(SampleEntity.Name))!;
        var nameComment = nameProp.FindAnnotation("CodeCraftKit:PropertyComment")?.Value as string;
        Assert.Equal("Name column comment", nameComment);
        var secretProp = entityType.FindProperty(nameof(SampleEntity.Secret))!;
        var secretComment = secretProp.FindAnnotation("CodeCraftKit:PropertyComment")?.Value as string;
        Assert.Equal("Secret column comment", secretComment);
    }

    [Fact]
    public void Seed_Data_Is_Present()
    {
        using var ctx = CreateContext();
        Assert.Equal(2, ctx.Samples.Count());
        Assert.Contains(ctx.Samples, e => e.Name == "Alpha");
        Assert.Contains(ctx.Samples, e => e.Name == "Beta");
    }

    [Fact]
    public void Soft_Delete_Filter_Works()
    {
        using var ctx = CreateContext();
        var all = ctx.Samples.ToList();
        Assert.Equal(2, all.Count);
        var beta = ctx.Samples.Single(e => e.Name == "Beta");
        beta.IsDeleted = true;
        ctx.SaveChanges();
        var visible = ctx.Samples.ToList();
        Assert.Single(visible); // Un seul visible après suppression logique
    }

    [Fact]
    public void Sensitive_And_Encrypted_Annotations_Set()
    {
        using var ctx = CreateContext();
        var entityType = ctx.Model.FindEntityType(typeof(SampleEntity))!;
        var secretProp = entityType.FindProperty(nameof(SampleEntity.Secret))!;
        Assert.True(secretProp.FindAnnotation("CodeCraftKit:Sensitive")?.Value as bool? == true);
        Assert.True(secretProp.FindAnnotation("CodeCraftKit:Encrypted")?.Value as bool? == true);
    }

    [Fact]
    public void Index_Is_Configured()
    {
        using var ctx = CreateContext();
        var entityType = ctx.Model.FindEntityType(typeof(SampleEntity))!;
        var index = entityType.GetIndexes().Single(i => i.Properties.Any(p => p.Name == nameof(SampleEntity.Name)));
        Assert.True(index.IsUnique);
        Assert.Equal("IX_Sample_Name", index.GetDatabaseName());
    }
}
