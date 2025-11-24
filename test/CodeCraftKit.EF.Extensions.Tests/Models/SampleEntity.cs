using CodeCraftKit.EF.Extensions.Annotations;

namespace CodeCraftKit.EF.Extensions.Tests.Models;

[Comment("Sample entity table comment")]
[CkIndex("Name", Name = "IX_Sample_Name", IsUnique = true)]
[Seed("Id=1;Name=Alpha;IsDeleted=false"), Seed("Id=2;Name=Beta;IsDeleted=false")]
public class SampleEntity
{
    public int Id { get; set; }

    [Comment("Name column comment")]
    public string Name { get; set; } = string.Empty;

    [Sensitive]
    [Encrypted]
    [Comment("Secret column comment")]
    public string Secret { get; set; } = string.Empty;

    [SoftDelete]
    public bool IsDeleted { get; set; }
}
