namespace CodeCraftKit.EF.Extensions.Annotations;

[AttributeUsage(AttributeTargets.Property)]
public sealed class EncryptedAttribute : Attribute
{
    public string? Key { get; }
    public EncryptedAttribute(string? key = null) => Key = key;
}
