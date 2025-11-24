using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using CodeCraftKit.EF.Extensions.Annotations;
using CommentAttribute = CodeCraftKit.EF.Extensions.Annotations.CommentAttribute; // Avoid EF Core conflict

namespace CodeCraftKit.EF.Extensions;

public static class Extensions
{
    public static void ApplyComments(this ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var clrType = entityType.ClrType;
            if (clrType == null) continue;
            var entityBuilder = modelBuilder.Entity(clrType);
            var entityComment = (CommentAttribute?)Attribute.GetCustomAttribute(clrType, typeof(CommentAttribute), inherit: false);
            if (entityComment != null)
            {
                // EF Core 8+ retire les commentaires du modèle runtime, on ajoute une annotation miroir
                entityBuilder.ToTable(t => t.HasComment(entityComment.Text));
                entityBuilder.HasAnnotation("CodeCraftKit:EntityComment", entityComment.Text);
            }
            foreach (var property in clrType.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
            {
                var propertyComment = (CommentAttribute?)Attribute.GetCustomAttribute(property, typeof(CommentAttribute), inherit: false);
                if (propertyComment != null)
                {
                    // Idem pour les propriétés
                    var propBuilder = entityBuilder.Property(property.Name).HasComment(propertyComment.Text);
                    propBuilder.HasAnnotation("CodeCraftKit:PropertyComment", propertyComment.Text);
                }
            }
        }
    }

    // ---- INDEXES ----
    private static void ApplyIndexes(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var clrType = entityType.ClrType;
            if (clrType == null) continue;
            var entityBuilder = modelBuilder.Entity(clrType);
            var indexAttributes = clrType.GetCustomAttributes<CkIndexAttribute>(inherit: false);
            foreach (var idxAttr in indexAttributes)
            {
                if (idxAttr.PropertyNames.Length == 0) continue;
                var indexBuilder = entityBuilder.HasIndex(idxAttr.PropertyNames);
                if (idxAttr.IsUnique) indexBuilder.IsUnique();
                if (!string.IsNullOrWhiteSpace(idxAttr.Name)) indexBuilder.HasDatabaseName(idxAttr.Name);
                if (idxAttr.IncludeProperties?.Length > 0)
                {
                    indexBuilder.HasAnnotation("CodeCraftKit:Index:Includes", string.Join(',', idxAttr.IncludeProperties));
                }
                if (!string.IsNullOrWhiteSpace(idxAttr.Filter)) indexBuilder.HasFilter(idxAttr.Filter);
            }
        }
    }

    // ---- SOFT DELETE ----
    private static void ApplySoftDelete(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var clrType = entityType.ClrType;
            if (clrType == null) continue;
            var softDeleteProp = clrType.GetProperties(BindingFlags.Instance | BindingFlags.Public)
                .FirstOrDefault(p => p.GetCustomAttribute<SoftDeleteAttribute>(false) != null);
            if (softDeleteProp == null) continue;
            if (softDeleteProp.PropertyType != typeof(bool) && softDeleteProp.PropertyType != typeof(bool?)) continue;

            var parameter = Expression.Parameter(clrType, "e");
            var efPropertyCall = Expression.Call(typeof(Microsoft.EntityFrameworkCore.EF), nameof(Microsoft.EntityFrameworkCore.EF.Property), new[] { typeof(bool) }, parameter, Expression.Constant(softDeleteProp.Name));
            var notDeletedExpr = Expression.Not(efPropertyCall);
            var lambda = Expression.Lambda(notDeletedExpr, parameter);
            modelBuilder.Entity(clrType).HasQueryFilter(lambda);
        }
    }

    // ---- SENSITIVE ----
    private static void ApplySensitive(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var clrType = entityType.ClrType;
            if (clrType == null) continue;
            var entityBuilder = modelBuilder.Entity(clrType);
            foreach (var property in clrType.GetProperties(BindingFlags.Instance | BindingFlags.Public))
            {
                if (property.GetCustomAttribute<SensitiveAttribute>(false) != null)
                {
                    entityBuilder.Property(property.Name).HasAnnotation("CodeCraftKit:Sensitive", true);
                }
            }
        }
    }

    // ---- ENCRYPTION ----
    private static void ApplyEncryption(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var clrType = entityType.ClrType;
            if (clrType == null) continue;
            var entityBuilder = modelBuilder.Entity(clrType);
            foreach (var property in clrType.GetProperties(BindingFlags.Instance | BindingFlags.Public))
            {
                var attr = property.GetCustomAttribute<EncryptedAttribute>(false);
                if (attr == null) continue;
                if (property.PropertyType != typeof(string)) continue;
                string key = attr.Key ?? "CodeCraftKit";
                var converter = new ValueConverter<string, string>(
                    v => InternalEncryption.Encrypt(v, key),
                    v => InternalEncryption.Decrypt(v, key));
                entityBuilder.Property(property.Name).HasConversion(converter).HasAnnotation("CodeCraftKit:Encrypted", true);
            }
        }
    }

    // ---- SEED DATA ----
    private static void ApplySeeds(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var clrType = entityType.ClrType;
            if (clrType == null) continue;
            var seedAttrs = clrType.GetCustomAttributes<SeedAttribute>(false).ToList();
            if (seedAttrs.Count == 0) continue;
            var instances = new List<object>();
            foreach (var seedAttr in seedAttrs)
            {
                var instance = Activator.CreateInstance(clrType)!;
                var pairs = seedAttr.Values.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                foreach (var pair in pairs)
                {
                    var kv = pair.Split('=', 2, StringSplitOptions.TrimEntries);
                    if (kv.Length != 2) continue;
                    var prop = clrType.GetProperty(kv[0], BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase);
                    if (prop == null || !prop.CanWrite) continue;
                    object? converted = ConvertString(kv[1], prop.PropertyType);
                    prop.SetValue(instance, converted);
                }
                instances.Add(instance);
            }
            if (instances.Count > 0) modelBuilder.Entity(clrType).HasData(instances.ToArray());
        }

        static object? ConvertString(string raw, Type targetType)
        {
            if (targetType == typeof(string)) return raw;
            if (targetType == typeof(int) || targetType == typeof(int?)) return int.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out var i) ? i : 0;
            if (targetType == typeof(Guid) || targetType == typeof(Guid?)) return Guid.TryParse(raw, out var g) ? g : Guid.Empty;
            if (targetType == typeof(bool) || targetType == typeof(bool?)) return bool.TryParse(raw, out var b) ? b : false;
            if (targetType == typeof(DateTime) || targetType == typeof(DateTime?)) return DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : DateTime.MinValue;
            if (targetType.IsEnum) return Enum.Parse(targetType, raw, ignoreCase: true);
            try { return Convert.ChangeType(raw, targetType, CultureInfo.InvariantCulture); } catch { return null; }
        }
    }

    // ---- IMMUTABILITE ----
    private static void ApplyImmutability(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var clrType = entityType.ClrType;
            if (clrType == null) continue;
            bool isImmutableEntity = clrType.GetCustomAttribute<ImmutableEntityAttribute>(false) != null;
            var entityBuilder = modelBuilder.Entity(clrType);

            foreach (var prop in clrType.GetProperties(BindingFlags.Instance | BindingFlags.Public))
            {
                bool propImmutable = prop.GetCustomAttribute<ImmutableAttribute>(false) != null;
                if (propImmutable)
                {
                    // Empêcher modification après insertion
                    entityBuilder.Property(prop.Name).Metadata.SetAfterSaveBehavior(Microsoft.EntityFrameworkCore.Metadata.PropertySaveBehavior.Throw);
                }
                if (prop.GetCustomAttribute<ProtectedColumnAttribute>(false) != null)
                {
                    // Protection colonne, empêcher modification après insertion
                    entityBuilder.Property(prop.Name).Metadata.SetAfterSaveBehavior(Microsoft.EntityFrameworkCore.Metadata.PropertySaveBehavior.Throw);
                    entityBuilder.Property(prop.Name).HasAnnotation("CodeCraftKit:ProtectedColumn", true);
                }
            }

            if (isImmutableEntity || clrType.GetCustomAttribute<ProtectedTableAttribute>(false) != null)
            {
                // Annotation pour usage runtime (ex: interception SaveChanges)
                entityBuilder.HasAnnotation("CodeCraftKit:ImmutableEntity", isImmutableEntity);
                entityBuilder.HasAnnotation("CodeCraftKit:ProtectedTable", true);
            }
        }
    }

    // ---- PROTECTION BASE DE DONNEES ----
    private static void ApplyDatabaseProtection(ModelBuilder modelBuilder)
    {
        // Générer triggers SQL pour empêcher UPDATE/DELETE direct (SQLite support basique via raise)
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var clrType = entityType.ClrType;
            if (clrType == null) continue;
            bool isImmutableEntity = clrType.GetCustomAttribute<ImmutableEntityAttribute>(false) != null;
            bool isProtectedTable = clrType.GetCustomAttribute<ProtectedTableAttribute>(false) != null;
            if (!isImmutableEntity && !isProtectedTable) continue;
            var tableName = entityType.GetTableName();
            if (string.IsNullOrEmpty(tableName)) continue;
            // Pour SQLite, création d'un trigger BEFORE UPDATE/DELETE
            modelBuilder.Entity(clrType).ToTable(tableName, t =>
            {
                t.HasComment($"Table protégée : {tableName}");
                t.Annotation("CodeCraftKit:Sql:Immutable:UpdateTrigger",
                    $"CREATE TRIGGER IF NOT EXISTS trg_no_update_{tableName} BEFORE UPDATE ON {tableName} BEGIN SELECT RAISE(FAIL, 'Protected entity {tableName} update not allowed'); END;");
                t.Annotation("CodeCraftKit:Sql:Immutable:DeleteTrigger",
                    $"CREATE TRIGGER IF NOT EXISTS trg_no_delete_{tableName} BEFORE DELETE ON {tableName} BEGIN SELECT RAISE(FAIL, 'Protected entity {tableName} delete not allowed'); END;");
            });
        }
    }

    // Public façade to apply everything
    public static void ApplyAll(this ModelBuilder modelBuilder)
    {
        ApplyComments(modelBuilder);
        ApplyIndexes(modelBuilder);
        ApplySoftDelete(modelBuilder);
        ApplySensitive(modelBuilder);
        ApplyEncryption(modelBuilder);
        ApplySeeds(modelBuilder);
        ApplyImmutability(modelBuilder);
        ApplyDatabaseProtection(modelBuilder);
    }
}

internal static class InternalEncryption
{
    public static string Encrypt(string? value, string key)
    {
        if (value == null) return value!;
        var chars = value.ToCharArray();
        for (int i = 0; i < chars.Length; i++) chars[i] = (char)(chars[i] ^ key[i % key.Length]);
        return Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(new string(chars)));
    }
    public static string Decrypt(string? value, string key)
    {
        if (value == null) return value!;
        try
        {
            var bytes = Convert.FromBase64String(value);
            var str = System.Text.Encoding.UTF8.GetString(bytes);
            var chars = str.ToCharArray();
            for (int i = 0; i < chars.Length; i++) chars[i] = (char)(chars[i] ^ key[i % key.Length]);
            return new string(chars);
        }
        catch { return value; }
    }
}
