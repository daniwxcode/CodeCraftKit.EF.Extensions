using System;

namespace CodeCraftKit.EF.Extensions.Annotations;

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class ImmutableEntityAttribute : Attribute {}
