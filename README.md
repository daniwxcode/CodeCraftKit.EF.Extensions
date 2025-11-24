# CodeCraftKit.EF.Extensions

Extensions et attributs pour simplifier la configuration Entity Framework Core: commentaires, index, seed data, suppression logique, propriétés sensibles/chiffrées, immutabilité et protection contre les mises à jour directes en base.

## Fonctionnalités
- Attributs d’annotation
  - `Comment` (table/colonne)
  - `CkIndex` (index, unicité, includes, filtre)
  - `Seed` (données de semence)
  - `SoftDelete` (filtre global IsDeleted)
  - `Sensitive` et `Encrypted` (annotation + conversion de valeur simple)
  - `ImmutableEntity` et `Immutable` (interdiction de modification)
  - `ProtectedTable` et `ProtectedColumn` (protection DB contre modifications externes)
- Extensions `ModelBuilder`
  - `ApplyAll` applique tous les comportements ci-dessus
  - Miroir des commentaires au runtime via annotations `CodeCraftKit:EntityComment` et `CodeCraftKit:PropertyComment`
- Intercepteur EF Core
  - `ImmutableSaveChangesInterceptor` empêche les updates/deletes sur entités immuables et modifications de propriétés immuables
- Protection base (SQLite de démonstration)
  - Génération de triggers `BEFORE UPDATE/DELETE` pour les tables protégées/immuables

## Prérequis
- EF Core (provider relationnel). Exemple de tests: SQLite en mémoire.
- .NET cible du repository (voir fichiers de projet).

## Mise en place rapide
1) Dans votre `DbContext`, appliquez les extensions dans `OnModelCreating`:

```csharp
protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    modelBuilder.ApplyAll();
    base.OnModelCreating(modelBuilder);
}
```

2) Enregistrez l’intercepteur d’immuabilité (optionnel mais recommandé si vous utilisez `ImmutableEntity`/`Immutable`):

```csharp
protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
{
    optionsBuilder.AddInterceptors(new ImmutableSaveChangesInterceptor());
}
```

Via DI:
```csharp
services.AddDbContext<MyDbContext>(options =>
{
    options.UseSqlServer(connStr);
    options.AddInterceptors(new ImmutableSaveChangesInterceptor());
});
```

3) Protection base (triggers) – SQLite (démo)
- Après `Database.EnsureCreated()` et avant d’utiliser la base, créez les triggers à partir du modèle:

```csharp
ctx.ApplyProtectionTriggers();
```

En production, générez ces triggers dans vos migrations plutôt que dynamiquement.

## Utilisation des attributs
### Exemple d’entité
```csharp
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
```

### Immutabilité et protection
- Empêcher toute modification/suppression via EF: marquez la classe avec `ImmutableEntity`.
- Empêcher la modification d’une propriété après insertion: marquez la propriété avec `Immutable`.
- Empêcher les mises à jour/suppressions directes en base: marquez la classe avec `ProtectedTable` et/ou la propriété avec `ProtectedColumn` (et générez des triggers via migrations ou `ApplyProtectionTriggers()` en SQLite).

```csharp
[ImmutableEntity]
[ProtectedTable]
public class ImmutableTableEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class ProtectedColumnEntity
{
    public int Id { get; set; }

    [ProtectedColumn]
    public string Code { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;
}
```

## Notes sur les commentaires (EF Core 8+)
Le modèle runtime optimisé ne stocke pas toujours les commentaires; `GetComment()` peut lever une exception. Ce projet reflète les commentaires en annotations runtime:
- Table: `CodeCraftKit:EntityComment`
- Colonne: `CodeCraftKit:PropertyComment`

Vous pouvez aussi lire le modèle design-time via `DbContext.GetService<IDesignTimeModel>().Model`.

## Tests
- Projets tests sous `test/` illustrent: commentaires, seed, soft delete, index, immutabilité, protection par triggers SQLite.
- Exemple d’exécution: `dotnet test`

## Fichiers clés
- `src/Extensions.cs`: implémentation `ApplyAll` et des règles (commentaires, index, soft delete, sensitive/encrypted, seed, immutabilité, protection DB)
- `src/Interceptors/ImmutableSaveChangesInterceptor.cs`: intercepteur SaveChanges
- `src/Annotations/*.cs`: attributs disponibles (`Comment`, `CkIndex`, `Seed`, `SoftDelete`, `Sensitive`, `Encrypted`, `ImmutableEntity`, `Immutable`, `ProtectedTable`, `ProtectedColumn`)
- `test/CodeCraftKit.EF.Extensions.Tests/*`: scénarios de tests

## Limitations
- Triggers de protection fournis à titre d’exemple pour SQLite. Pour d’autres SGBD, adaptez les scripts et générez-les via migrations.
- Le chiffrement des chaînes est un exemple simple (XOR + Base64) non destiné à la production.

## Exemples de triggers par SGBD

SQL Server:
```sql
CREATE TRIGGER trg_no_update_MaTable
ON dbo.MaTable
INSTEAD OF UPDATE
AS
BEGIN
    RAISERROR('Protected entity MaTable update not allowed', 16, 1);
    ROLLBACK TRANSACTION;
END
GO

CREATE TRIGGER trg_no_delete_MaTable
ON dbo.MaTable
INSTEAD OF DELETE
AS
BEGIN
    RAISERROR('Protected entity MaTable delete not allowed', 16, 1);
    ROLLBACK TRANSACTION;
END
GO
```

PostgreSQL:
```sql
CREATE OR REPLACE FUNCTION no_update_matable()
RETURNS trigger AS $$
BEGIN
    RAISE EXCEPTION 'Protected entity MaTable update not allowed';
END; $$ LANGUAGE plpgsql;

CREATE TRIGGER trg_no_update_matable
BEFORE UPDATE ON "MaTable"
FOR EACH ROW EXECUTE FUNCTION no_update_matable();

CREATE OR REPLACE FUNCTION no_delete_matable()
RETURNS trigger AS $$
BEGIN
    RAISE EXCEPTION 'Protected entity MaTable delete not allowed';
END; $$ LANGUAGE plpgsql;

CREATE TRIGGER trg_no_delete_matable
BEFORE DELETE ON "MaTable"
FOR EACH ROW EXECUTE FUNCTION no_delete_matable();
```

## Exemple de migration pour émettre des triggers (SQLite)
```csharp
protected override void Up(MigrationBuilder migrationBuilder)
{
    migrationBuilder.Sql("CREATE TRIGGER IF NOT EXISTS trg_no_update_MaTable BEFORE UPDATE ON MaTable BEGIN SELECT RAISE(FAIL, 'Protected entity MaTable update not allowed'); END;");
    migrationBuilder.Sql("CREATE TRIGGER IF NOT EXISTS trg_no_delete_MaTable BEFORE DELETE ON MaTable BEGIN SELECT RAISE(FAIL, 'Protected entity MaTable delete not allowed'); END;");
}

protected override void Down(MigrationBuilder migrationBuilder)
{
    migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_no_update_MaTable;");
    migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_no_delete_MaTable;");
}
```

## Licence
Voir le dépôt d’origine si applicable.
