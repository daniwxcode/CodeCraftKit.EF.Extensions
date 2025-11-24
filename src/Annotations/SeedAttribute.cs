namespace CodeCraftKit.EF.Extensions.Annotations;

[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
public sealed class SeedAttribute : Attribute
{
    // Format: "Id=1;Name=Alpha" ; each pair separated by ';' each key/value by '='
    public string Values { get; }
    public SeedAttribute(string values) => Values = values;
}
