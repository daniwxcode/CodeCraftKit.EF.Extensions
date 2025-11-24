namespace CodeCraftKit.EF.Extensions.Annotations;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Property)]
public class CommentAttribute : Attribute
{
    public string Text { get; }

    public CommentAttribute(string text)
    {
        Text = text;
    }
}
