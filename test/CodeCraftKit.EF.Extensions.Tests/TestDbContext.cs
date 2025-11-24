using CodeCraftKit.EF.Extensions;
using CodeCraftKit.EF.Extensions.Tests.Models;
using Microsoft.EntityFrameworkCore;

namespace CodeCraftKit.EF.Extensions.Tests;

public class TestDbContext : DbContext
{
    public DbSet<SampleEntity> Samples => Set<SampleEntity>();

    public TestDbContext(DbContextOptions<TestDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyAll();
        base.OnModelCreating(modelBuilder);
    }
}
