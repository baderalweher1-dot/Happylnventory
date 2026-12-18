# HappyInventory Migration Notes

Running record of decisions made while migrating **WarehouseSystem** (`D:\System\WarehouseSystem`,
.NET 7) into **HappyInventory** (`D:\TFS\HappyInventory\HappyInventory`, .NET 10).

The source solution is **read-only** for the duration of this migration. It keeps its original
names and structure; nothing in this document should be applied back to it.

---

## Naming decisions

### `ServiceOperationResult` → `OperationResult`

The SharedKernel result type is renamed. The `Service` prefix was considered redundant.

This is a **pure rename** — properties, methods, behaviour and business logic are unchanged.

All three declarations in the file were renamed, along with their constructors:

| WarehouseSystem | HappyInventory |
|---|---|
| `ServiceOperationResult<T>` | `OperationResult<T>` |
| `ServiceOperationResult<T1,T2> where T2 : struct` | `OperationResult<T1,T2> where T2 : struct` |
| `ServiceOperationResult` (non-generic) | `OperationResult` (non-generic) |

The file was renamed `ServiceOperationResult.cs` → `OperationResult.cs`.

**Applies to all future migration work.** In the source the type appears 45 times: 6 in its own
declaration file and 39 across six Domain files — `IItemService.cs`, `IUserService.cs`,
`IWarehouseService.cs`, `ItemsService.cs`, `UserService.cs`, `WarehouseService.cs`. Every one of
those must become `OperationResult` when Domain is migrated. No Web controller references the
type by name (controllers consume it via `var`), so the Web layer needs no rename edits.

Usage split in the source: 22 non-generic, 22 single-arg `<T>`, and the two-arg `<T1,T2>` overload
is never used outside its own declaration. It was migrated anyway — see "preserved as-is" below.

---

## Structural decisions

### `RoleEnum` is intentionally duplicated

`RoleEnum` exists in two places, with identical members (`Admin = 1, Management = 2, Auditor = 3`):

- `SharedKernel\Enums.cs` → `SharedKernel.RoleEnum`
- `Entity\Entity\Role.cs` → `Entity.Entity.RoleEnum`

**Decision: keep both, unchanged.** Neither is merged or deleted.

This mirrors WarehouseSystem exactly. Entity uses its *own* copy, which is why the Entity project
compiles without a project reference to SharedKernel — that dependency edge does not exist and
must not be introduced to "fix" the duplication.

⚠️ **Known latent risk.** Any file that does `using SharedKernel;` *and* `using Entity.Entity;`
*and* references `RoleEnum` unqualified will fail to compile with **CS0104 (ambiguous reference)**.
The source avoids this by accident — `RoleEnum` is only referenced inside the Entity project.
If this surfaces during the Domain or Web migration, resolve it at that point by fully qualifying
the reference; do not pre-emptively delete either enum.

### Types preserved despite having no usages

Per the "do not redesign or simplify" instruction, the following were migrated verbatim even
though nothing in the source references them: `OperationResult<T1,T2>`, `DataTableMobile<T>`,
`DataTableParams`, `GroupHook`, `GroupHook<T1,T2,T3>`, `ResourcesHook<T1,T2,T3>`,
`StatusColorHook<T1,T2,T3>`, `LocationHook`, `Hook<T>`, `SharedKernel.RoleEnum`, and
`Enums.GetValues<T>()`.

Actually load-bearing in the source: `DataTable<T>` (15 usages), `Errors` (15),
`Hook<T1,T2>` used as `Hook<Guid,string>` (6).

### Quirks deliberately preserved

- **`IsSuccessfull`** keeps its original spelling. Renaming it would break the Angular client,
  which deserialises this property name.
- **The `Errors` enum numbering gap** is intentional: values run `0`–`12`, then jump to
  `UserNotAuthorized = 16`. Values are serialised to the Angular client, so renumbering would be
  a breaking API change.
- **`OperationResult` has a property named `Errors` and also references the enum type `Errors`**
  in `List<Errors> ErrorCodes`. This compiles — C# resolves `Errors` as a type in type position —
  but it is fragile. Left as-is.
- **Block-scoped namespaces, explicit `using` directives and original formatting** are preserved
  throughout, even where `ImplicitUsings` makes some `using` lines redundant.

---

## Project configuration decisions

### `Nullable` temporarily set to `disable`

All four target projects were switched from `<Nullable>enable</Nullable>` to `disable`, matching
WarehouseSystem. The source was written without nullable annotations; migrating it under `enable`
would produce a large volume of CS8xxx warnings and obscure real problems.

**This is temporary.** Re-enable per project once migration is complete and the code can be
annotated deliberately.

### Package versions

All packages were moved from the .NET 7 line to the .NET 10 servicing line (`10.0.16`), with
compatibility verified against each package's nuspec rather than assumed. Notable deviations
from a straight version bump:

- **`Microsoft.Extensions.Logging.Console` was dropped** — it ships in the ASP.NET Core shared
  framework on net10.0, and an explicit reference triggers NU1510.
- **`Microsoft.Bcl.Cryptography` 10.0.16 was pinned** in Web to override the vulnerable 10.0.2
  pulled in transitively by `Microsoft.IdentityModel.Tokens` (GHSA-jhxf-6qff-p2jg, high severity).
- **`System.IdentityModel.Tokens.Jwt` 8.19.2 was promoted** from transitive to a direct reference,
  because `AuthController` uses `JwtSecurityTokenHandler` directly.
- **`Serilog.Sinks.SQLite` 7.0.0** has no `net10.0` build (max TFM `net8.0`) and resolves forward.
  Its backing stack changed from `System.Data.SQLite.Core` to `Microsoft.Data.Sqlite` between
  6.0.0 and 7.0.0, but the `WriteTo.SQLite(sqliteDbPath:, tableName:)` call site is unaffected.
- **SharedKernel's five EF Core packages and `Newtonsoft.Json` are unused** — its code imports only
  BCL namespaces. They were kept to mirror the source, but contribute nothing and could be dropped.

### Swagger rewritten for Microsoft.OpenApi v2

Swashbuckle `6.5.0` → `10.3.1` brings in Microsoft.OpenApi **v2**, which is a breaking API change.
Three edits were required in `Web\Program.cs`:

1. `using Microsoft.OpenApi.Models;` → `using Microsoft.OpenApi;` — the `.Models` namespace no
   longer exists; all model types moved up one level.
2. `OpenApiSecurityScheme.Reference` was removed. Security requirements are now keyed by
   `OpenApiSecuritySchemeReference("Bearer", document)`.
3. `AddSecurityRequirement` now takes a `Func<OpenApiDocument, OpenApiSecurityRequirement>` rather
   than the requirement directly, so the reference can bind to the host document.

### Configuration and secrets

- **No secrets were copied from WarehouseSystem.** `AppSettings:Token` (the JWT signing key) and
  the SQL Server credentials in the commented-out connection string were replaced with
  placeholders. Supply real values via `dotnet user-secrets` or environment variables.
- **`UserSecretsId` was deliberately not copied** — reusing the source GUID would make
  HappyInventory read WarehouseSystem's development secret store. Run `dotnet user-secrets init`.
- **The SQLite database file is named `HappyInventory.db`**, not the source's `WarehouseDB.db`.
- **`dotnet-ef` is pinned to `10.0.16`** in `Web\.config\dotnet-tools.json` (the source pinned
  9.0.6, which cannot drive an EF Core 10 runtime).

### Deferred

Not yet migrated, and tracked here so they are not forgotten: Serilog wiring
(`WriteTo.SQLite` + `UseSerilog`), JWT authentication wiring, `DbContext` registration, the CORS
policy, SPA wiring (`AddSpaStaticFiles` / `UseSpa`), the npm MSBuild targets
(`DebugEnsureNodeEnv`, `PublishRunWebpack`), and the Angular client under `Web\client`.

⚠️ **JWT claim mapping** is a known runtime risk that will not surface at compile time: the source
issues tokens with `JwtSecurityTokenHandler`, while ASP.NET Core 8+ reads them with
`JsonWebTokenHandler` by default, which maps claim types differently. Verify claim lookups in
`SessionProvider` and the controllers when Domain and Web are migrated.

---

## Migration log

### SharedKernel — migrated

Five files, copied dependency-first. No NuGet packages or project references were added;
SharedKernel remains a leaf project depending only on the BCL.

| WarehouseSystem | HappyInventory | Change |
|---|---|---|
| `SharedKernel\Enums.cs` | `SharedKernel\Enums.cs` | verbatim |
| `SharedKernel\DataTableParams.cs` | `SharedKernel\DataTableParams.cs` | verbatim |
| `SharedKernel\DataTable.cs` | `SharedKernel\DataTable.cs` | verbatim |
| `SharedKernel\Hooks.cs` | `SharedKernel\Hooks.cs` | verbatim |
| `SharedKernel\ServiceOperationResult.cs` | `SharedKernel\OperationResult.cs` | **renamed** (file, 3 classes, 3 constructors) |

### Entity — migrated

All 14 C# files, copied byte-for-byte in five dependency-ordered waves. **SHA-256 verified
identical to source, 14/14.** No NuGet packages, no project references, and no code changes were
required — Entity migrated to .NET 10 verbatim. It remains a leaf project depending only on the
BCL and its existing packages.

| Wave | Files |
|---|---|
| 1 — Base classes | `Entity\ParentEntity.cs` |
| 2 — Entity classes (atomic unit) | `Country.cs`, `Role.cs`, `User.cs`, `Warehouse.cs`, `WarehouseItem.cs` |
| 3 — Database context | `Context\AppDbContext.cs` |
| 4 — Work context | `WorkContext\LoggedInUser.cs`, then `WorkContext\SessionProvider.cs` |
| 5 — Seed data | `SeedCountries.cs`, `SeedItems.cs`, `SeedRole.cs`, `SeedUser.cs`, `SeedWarehouse.cs` |

Decisions applied: `User.cs` keeps `namespace Entity` (**not** `Entity.Entity`);
`ParentEntity.cs` keeps `namespace UsersModule.Entity`; both `RoleEnum` declarations kept
separate; the dead `using static System.Runtime.InteropServices.JavaScript.JSType;` kept in
`SeedUser.cs`; Arabic strings and the hardcoded `P@ssw0rd` seed password preserved.

Build: `0 warnings, 0 errors`.

⚠️ **`User.cs`'s `namespace Entity` is load-bearing.** `SeedUser.cs` has no `using Entity.Entity;`
and finds `User` only by walking out to the enclosing `Entity` namespace. Moving `User` into
`Entity.Entity` breaks `SeedUser.cs`.

⚠️ **Seed JSON data files are NOT in the Entity project.** All five seeders read
`AppContext.BaseDirectory\SeedData\<name>.json`, but those files live in `Web\SeedData\`
(`countries.json`, `items.json`, `role.json`, `users.json`, `warehouses.json`). They reach the
output directory via the Web SDK's default `**/*.json` Content glob, not via any explicit rule in
`Web.csproj`. **This is a Web-phase item.** Entity compiles without them; the seeders log and
return harmlessly when the files are absent.

### Domain — migrated

All 32 C# files, copied byte-for-byte in five dependency-ordered groups, with the approved
`ServiceOperationResult` → `OperationResult` rename applied to six files.

| Group | Files | Rename sites |
|---|---|---|
| 1 — DTOs | 18 files under `DTO\` | 0 |
| 2 — Repository contract | `Repositories\IRepository.cs` | 0 |
| 3 — Repository impl | `Repositories\Repository.cs` | 0 |
| 4 — Interfaces | 6 files under `Interface\` | 13 |
| 5 — Services | 6 files under `Service\` | 26 |

**Exactly 39 replacements**, matching the analysis prediction: `IItemService.cs` 4,
`IUserService.cs` 5, `IWarehouseService.cs` 4, `ItemsService.cs` 8, `UserService.cs` 10,
`WarehouseService.cs` 8. Split by arity: 18 non-generic → `OperationResult`, 21 single-arg →
`OperationResult<T>`. `OperationResult<T1,T2>` remains unused, exactly as in the source.

Verification: the 26 untouched files are **SHA-256 identical** to source; the 6 renamed files match
source-text-plus-substitution byte-for-byte, proving the rename was the only change.

Build: `0 errors`, **3 expected CS8632 warnings** — see below.

Decisions applied: `Repository.cs` keeps `namespace Entity.Repositories` despite living under
`Domain\Repositories\`; the six DTOs keep the bare `DTO` namespace; `LogsData.cs` keeps its three
`string?` annotations; all pre-existing bugs preserved verbatim.

⚠️ **`Repository.cs`'s `namespace Entity.Repositories` is load-bearing** — `Web\Program.cs` does
`using Entity.Repositories;` to register `Repository<>`.

⚠️ **The bare `DTO` namespace is load-bearing** — interfaces, services and Web controllers all do
`using DTO;`.

**Expected warnings (do not suppress):** `Domain\DTO\Serilog\LogsData.cs` lines 11, 13 and 15 each
raise **CS8632** (`string?` used outside a nullable annotations context) because `Nullable` is set
to `disable`. This is not a .NET 10 regression — WarehouseSystem has the same setting and the same
three warnings. They will disappear naturally when `Nullable` is re-enabled.

**RoleEnum:** Domain uses neither `RoleEnum` — zero occurrences in all 32 files. `ItemsService.cs`
and `WarehouseService.cs` do import both `SharedKernel` and `Entity.Entity`, so the CS0104 surface
exists, but `RoleEnum` is the only name those namespaces share and neither file references it.
No ambiguity occurs.

### Web — not started

---

## Known issues carried over from WarehouseSystem

Found during analysis and **deliberately preserved** under the "no unrelated changes" rule.
Recorded here for review after the migration completes. None of these were introduced by the
migration.

| Location | Issue |
|---|---|
| `Domain\Service\AuthService.cs:46` | `InitialiseCurrentUser(loggedInUser)` is called **before** the password check on line 48. The method still returns `null` on a bad password, so it is not an auth bypass, but the session is populated for a failed login. **Highest-priority item here.** |
| `Domain\Service\ItemsService.cs:167` | `item.WarehouseId = item.WarehouseId;` — self-assignment. `form.WarehouseId` was almost certainly intended, so warehouse changes are silently ignored on update. |
| `Domain\Service\ItemsService.cs:71` | Reports `Errors.ItemNotFound` when an item name **already exists**; `NameFieldAlreadyExist` looks intended. |
| `Domain\Service\WarehouseService.cs:34` | Same pattern for a duplicate warehouse name. |
| `Domain\Service\UserService.cs:31, 101` | Same pattern for a duplicate email. |
| `Domain\Service\LogsService.cs:27` | Hardcoded `"Data Source=Logs.db"`, bypassing both configuration and the injected `AppDbContext`. |
| `Entity\SeedData\SeedCountries.cs`, `SeedItems.cs`, `SeedWarehouse.cs` | All log *"ملف role.json غير موجود"* ("role.json not found") regardless of which file is actually missing. |
| `Entity\SeedData\SeedUser.cs:29` | Hardcoded seed password `P@ssw0rd`. |
| `Domain\Interface\IItemService.cs` | Interface/implementation name mismatch: `IItemService` ↔ `ItemsService`. |

## Open item: SharedKernel file encoding

The five SharedKernel files were written out as text rather than copied byte-for-byte, and so
differ from the source in whitespace only:

- **No UTF-8 BOM** (source has one).
- **LF line endings** instead of the source's CRLF.
- A **trailing newline added** to `Enums.cs` and `Hooks.cs`, which end without one in the source.

Code content is identical — verified by comparing with line endings normalised and trailing
whitespace trimmed — and the project builds clean, because those files are pure ASCII. But this is
inconsistent with Entity and Domain, which were copied byte-for-byte and retain UTF-8 BOM + CRLF.
**Decide whether to re-copy the SharedKernel files byte-for-byte for consistency before committing.**
