using CodeCraftKit.EF.Extensions.Annotations;

namespace CodeCraftKit.EF.Extensions.Tests.Models;

public class ProtectedColumnEntity
{
    public int Id { get; set; }

    [ProtectedColumn]
    public string Code { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;
}
