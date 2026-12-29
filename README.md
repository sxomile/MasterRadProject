# SQL Server vs. MongoDB

ASP.NET Core Web API that runs the same logical operations against SQL Server (ADO.NET) and MongoDB (official driver),
for six data-modeling cases:

1. Student and Place
2. Manufacturer, Place and Date (seat history)
3. Teacher and Salary (weak entity)
4. Domestic and Foreign Supplier
5. Employee and Supervisor (recursive relationship)
6. Product, Part and Assembly

## Setup

Requires the .NET 10 SDK, SQL Server at `.\SQLEXPRESS` and MongoDB at `localhost:27017`.
Connection strings are in `src/MasterRad.Api/appsettings.json`.

```powershell
powershell -ExecutionPolicy Bypass -File database/sqlserver/create-database.ps1   # once; creates MasterRadDb
mongosh mongodb://localhost:27017/MasterRadDb database/mongodb/create-collections.js   # once; adds the validators
dotnet run --project src/MasterRad.Api --launch-profile http                      # http://localhost:5258
dotnet test
```

Swagger UI is at http://localhost:5258/swagger when the API runs in the Development environment.

MongoDB creates its other collections on the first insert. The `mongosh` step is safe to repeat: it updates the validators
and never changes data. Without it, only the API checks the type rules of Cases 4 and 6 in MongoDB.

The tests drop and recreate their own database, `MasterRadIntegrationTests`, on both servers. Never keep data in it.
Data entered through the API goes to `MasterRadDb`.

### Sample data

`database/sample-data/sample-data.json` holds a small set of invented records for all six cases. With the API running,
this loads the same records into both databases:

```powershell
powershell -ExecutionPolicy Bypass -File database/sample-data/load-sample-data.ps1
```

It stops without changing anything if either database already contains data.

## Structure

| Folder | Content |
|---|---|
| `database/sqlserver` | The original DDL scripts, unmodified, and the script that runs them |
| `database/mongodb` | Collection validators and the script that applies them |
| `database/sample-data` | Sample records and the script that loads them into both databases |
| `src/MasterRad.Api/Controllers` | HTTP only |
| `src/MasterRad.Api/Services` | Shared logic, unaware of the database |
| `src/MasterRad.Api/Repositories` | Interfaces, with one implementation in `SqlServer` and one in `Mongo` |
| `tests/MasterRad.IntegrationTests` | One suite per case, run against both databases |

The route selects the database: `/api/sql/studenti` or `/api/mongo/studenti`.
Sample requests are in `src/MasterRad.Api/MasterRad.Api.http`.

| Status | Meaning |
|---|---|
| 400 | A field is missing, too long or not allowed |
| 404 | The record does not exist |
| 409 | The key is already used, a referenced record does not exist, the record is still in use, or its type does not allow the change |

## MongoDB models (provisional)

**Case 1.** Places are shared and independent, so students reference them by key, and reads join them with `$lookup`.
The alternative is to copy the place name into each student: faster reads, but renaming a place must update many students.

```
mesta     { _id: pttBroj, naziv, skracenica }
studenti  { _id: mb, brojIndeksa, ime, prezime, adresa, pttPrebivaliste, pttRodnoMesto? }
```

**Case 2.** The seat history is embedded, because it is small, belongs to one manufacturer and is read together with it.
`Datum` has no attributes besides its key, so it becomes a value. Places stay referenced, as in Case 1.
`brojaci` holds the last id given out and stands in for `IDENTITY`, at the cost of one extra write per insert.

```
proizvodjaci { _id: int, naziv, skraceniNaziv?, telefon?, email?, webSajt?, godinaOsnivanja?, delatnost?,
               statusAktivan?, sedista: [{ pttBroj, od }] }
brojaci      { _id: "proizvodjaci", vrednost }
```

Rules that apply to both databases:

- Every column of `Sediste` is part of its key, so a seat is added or deleted, never updated.
- Several seats from the same date are allowed if the places differ, because the DDL allows them.
- In SQL Server, adding a seat also adds its `Datum` row if missing. Deleting a seat leaves that row in place.
- A manufacturer with seats cannot be deleted.

**Case 3.** Salaries are embedded, because a weak entity has no meaning without its owner. Deleting the teacher removes
them, like `ON DELETE CASCADE`. Every operation touches one document, so each is atomic without a transaction.

```
nastavnici { _id: maticniBroj, ime?, prezime?, plate: [{ redniBroj, datumIsplate?, iznos? }] }
```

Rules that apply to both databases:

- The client chooses `RedniBroj`. It is unique within one teacher and cannot be changed.
- `DatumIsplate` and `Iznos` are rounded to the precision of `DATETIME` (1/300 s) and `MONEY` (four decimals).
- `DatumIsplate` has no time zone. A value sent with one is converted to UTC first.

**Case 4.** Both types share one collection and differ by `tip`, as in the DDL. Only foreign suppliers have the `drzava`
field. The validator in `database/mongodb/dobavljaci.validator.json` replaces the two `CHECK` constraints.

```
dobavljaci { _id: sifra, naziv, adresa?, vrsta?, mesto?, tip: "D" | "S", drzava? }
```

Rules that apply to both databases:

- The API checks type and country first, so both databases return the same 400 error. Each database also enforces the rule.
- A supplier can change type if the country is added or removed in the same update.
- A blank country counts as no country. The DDL alone would accept an empty string for a foreign supplier.
- `mesto` is free text, not a reference to `Mesto`.

**Case 5.** The supervisor is referenced by key. Embedding subordinates would nest documents without a limit,
and moving an employee would mean moving a whole subtree.

```
zaposleni { _id: sifra, ime, prezime, nadredjeniSifra }
```

Rules that apply to both databases:

- The first employee is entered as their own supervisor, the only way to satisfy `NOT NULL` in an empty table.
- Employees may supervise each other in a circle, because the DDL allows it. Queries that walk the hierarchy must expect it.
- An employee who supervises someone else cannot be deleted.

**Case 6.** One document per product. An assembly embeds its list of components, but only refers to the products themselves,
because one product can be used in many assemblies. The validator in `database/mongodb/proizvodi.validator.json` allows
either a part or an assembly, never both.

```
proizvodi { _id: sifra, naziv, vrsta: "D", tezina, cena }
proizvodi { _id: sifra, naziv, vrsta: "S", stavke: [{ proizvodSifra, kolicina }] }
```

Rules that apply to both databases:

- A part must have a weight and a price, and an assembly cannot have them. Both are rounded to two decimals.
- A product cannot change type.
- An assembly cannot contain itself. Longer circles (A contains B, B contains A) are not checked.
- A product cannot be deleted while it is a component or has components.

## Known differences between the databases

- **Referential integrity.** SQL Server enforces foreign keys. MongoDB has none, so the repository checks references
  with an extra query. A concurrent change between the check and the write can still leave a broken reference.
- **Specialization in Case 6.** The DDL alone accepts a product without a `Deo` or `Sklop` row, or with both; the SQL
  repository prevents this with a transaction. In MongoDB, the validator guarantees it in the database itself.
- **Letter case in keys.** SQL Server compares text keys without regard to case (`ab` = `AB`); MongoDB does not.
  This has no effect on numeric postal codes and identity numbers.
- **Text length.** The database uses a UTF-8 collation, so `VARCHAR(n)` limits bytes, and `č` or a Cyrillic letter takes two.
  The API applies the same limit to both databases.
- **Indexes.** Only primary keys are indexed in both databases, as a neutral starting point for later measurements.
