namespace CodeCraftKit.EF.Extensions.Annotations;

[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
public sealed class CkIndexAttribute : Attribute
{
    public string[] PropertyNames { get; }
    public bool IsUnique { get; set; }
    public string? Name { get; set; }
    public string[]? IncludeProperties { get; set; }
    public string? Filter { get; set; }

    public CkIndexAttribute(params string[] propertyNames)
    {
        PropertyNames = propertyNames;
    }
}
