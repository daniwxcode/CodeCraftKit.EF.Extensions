using CodeCraftKit.EF.Extensions.Annotations;

namespace CodeCraftKit.EF.Extensions.Tests.Models;

[ImmutableEntity]
public class ImmutableTableEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}
