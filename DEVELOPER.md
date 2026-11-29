# Iconclass Developer Guide

This is a practical guide for developers who want to run the Iconclass services, import the data, query the database, call the API, or add the Iconclass endpoints to their own ASP.NET Core API. For how Iconclass works internally (notation grammar, doubled letters, keys, data files), see [README.md](README.md).

- [Iconclass Developer Guide](#iconclass-developer-guide)
  - [1. Overview](#1-overview)
    - [What It Does](#what-it-does)
    - [How It Is Meant to Be Used](#how-it-is-meant-to-be-used)
    - [Components](#components)
  - [2. Quick Start](#2-quick-start)
  - [3. Importing Data](#3-importing-data)
    - [With the CLI](#with-the-cli)
    - [Automatically, from the API](#automatically-from-the-api)
    - [What the Import Does](#what-the-import-does)
  - [4. The Database Schema](#4-the-database-schema)
    - [Tables](#tables)
    - [Key Concepts](#key-concepts)
    - [Useful Queries](#useful-queries)
  - [5. API Endpoints](#5-api-endpoints)
    - [Status](#status)
    - [Languages](#languages)
    - [Roots](#roots)
    - [Parse](#parse)
    - [Lookup](#lookup)
    - [A Complete Building Session](#a-complete-building-session)
  - [6. Adding the Iconclass API to Your Own API](#6-adding-the-iconclass-api-to-your-own-api)
    - [Minimal Setup](#minimal-setup)
    - [Options](#options)
    - [Binding Options from Configuration](#binding-options-from-configuration)
    - [Startup, Seeding and Logs](#startup-seeding-and-logs)
    - [Docker](#docker)
    - [Using the Service without Controllers](#using-the-service-without-controllers)
    - [Using another Storage](#using-another-storage)
  - [7. Working on the Solution](#7-working-on-the-solution)

## 1. Overview

### What It Does

[Iconclass](https://iconclass.org) is a classification system for the subjects of images. Each subject has an identifier, called a **notation**: for example `71H7` means "David and Bathsheba", and `25F23(LION)(+12)` means "beasts of prey: lion (+ heraldic animals)". The official data are distributed as plain text files in [iconclass/data](https://github.com/iconclass/data).

This solution turns those files into a fast, multilingual PostgreSQL database and offers two operations on top of it:

- **Parsing** takes any identifier and returns its **segments**, i.e. each step of its path from the root, with their texts in the requested language. The input can be messy: spaces like `71 H 71 31` and lowercase letters are fine. Bracketed text not in the official lists, like `11H(MY SAINT)`, is also supported, and so are keys and compounds like `14:49G9`. Invalid identifiers come with a specific error, together with the segments of their longest valid ancestor.
- **Building** (assisted lookup) helps users assemble an identifier step by step. Starting from a root class, at each step they type part of a label and pick a matching notation or key from a paged list. This makes it possible to find "Bathsheba bathing" without knowing that it is `71H71`.

Both operations are available:

- as a **REST API** (`Iconclass.Api`), or as a module to add to any ASP.NET Core API (`Iconclass.Api.Controllers`);
- as a **.NET library** (`IconclassService` in `Iconclass.Core`);
- from the **command line** (`icocl`), mostly for importing and testing.

### How It Is Meant to Be Used

A typical setup is a frontend (for instance an Angular component) backed by this API:

1. **Show an identifier**: call `parse` and display its segments as a breadcrumb, with each segment's text as a label.
2. **Build an identifier**:
   1. Call `roots` and let the user pick a root class.
   2. Call `lookup` while the user types, with the current identifier, the typed text, and whether a notation or a key is wanted.
   3. The user picks an entry: its `notation` becomes the new current identifier.
   4. Repeat until done.

The data are read-only. They change only when the official Iconclass data are released again, and then you simply re-import them.

### Components

| project                     | what it is for                                                                                                                |
| --------------------------- | ----------------------------------------------------------------------------------------------------------------------------- |
| `Iconclass.Core`            | models, notation syntax, the repository interface `IIconclassRepository`, and `IconclassService` (all the parse/lookup logic) |
| `Iconclass.Import`          | reads the Iconclass data files into a complete in-memory data set                                                             |
| `Iconclass.PgSql`           | the PostgreSQL repository: database creation, bulk import, queries                                                            |
| `Iconclass.Api.Controllers` | the reusable API module (`AddIconclassServices`)                                                                              |
| `Iconclass.Api`             | a ready-to-run API host                                                                                                       |
| `icocl`                     | the CLI: `import`, `parse`, `lookup`                                                                                          |

## 2. Quick Start

You need the .NET 11 SDK, Docker (or any PostgreSQL 13+ server with the standard `pg_trgm` and `btree_gin` extensions), and git.

1. Get the Iconclass data:

   ```sh
   git clone --depth 1 https://github.com/iconclass/data /path/to/iconclass-data
   ```

2. Start PostgreSQL:

   ```sh
   docker run -d --name iconclass-db -e POSTGRES_PASSWORD=postgres -p 5432:5432 postgres:18
   ```

3. Import the data. This creates the database `iconclass` and takes about 30 seconds for all languages:

   ```sh
   cd icocl
   dotnet run -- import /path/to/iconclass-data
   ```

4. Try it from the CLI:

   ```sh
   dotnet run -- parse "25F23(LION)(+12)"
   dotnet run -- lookup 7 -t bath -r
   ```

5. Run the API, then open `http://localhost:5299/scalar` for the interactive reference:

   ```sh
   cd ../Iconclass.Api
   dotnet run
   ```

Steps 3 and 5 can be merged: if you set `Iconclass:DataDirectory` in `Iconclass.Api/appsettings.json` (or the environment variable `Iconclass__DataDirectory`) to the data folder, the API creates and seeds the database by itself on first start.

## 3. Importing Data

The input is always a local copy of [iconclass/data](https://github.com/iconclass/data), i.e. the folder containing `notations.txt`, `keys.txt`, `txt/` and `kw/`. To update the data, pull the repository and import again with `--force`. An import always **recreates** the database from scratch.

The API and `icocl` share the same seeder (`IconclassSeeder`, in `Iconclass.Import`). A database is recreated only if all its tables are Iconclass tables (prefix `ic_`). A database which also contains other tables, e.g. because of a wrong connection string, is never dropped: the import fails with an explicit message.

### With the CLI

```sh
icocl import <DATA_DIR> [-d <DATABASE>] [-l <LANGUAGE>]... [--no-shakespeare] [-f]
icocl info [-d <DATABASE>]
```

| option             | default     | meaning                                                                                                                                                         |
| ------------------ | ----------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `-d`, `--database` | `iconclass` | the database name                                                                                                                                               |
| `-l`, `--language` | all         | languages to import (repeatable), as BCP 47 (`ja`, `cs`) or folder codes (`jp`, `cz`). English is always imported, because it is the fallback for missing texts |
| `--no-shakespeare` | false       | skip the 748 text-only Shakespeare scene notations                                                                                                              |
| `-f`, `--force`    | false       | reimport even when the database is ready (it is recreated) |

The connection string template is read from `icocl/appsettings.json` (`ConnectionStrings:Default`, where `{0}` is the database name) and can be overridden with the `ConnectionStrings__Default` environment variable:

```sh
export ConnectionStrings__Default="Host=myhost;Username=me;Password=secret;Database={0}"
icocl import ./iconclass-data -l en -l de -l it
```

- `import` checks the database first: when it is ready, it does nothing, unless you add `--force`. A missing or incomplete database is imported.
- `info` shows whether the database is ready, and its metadata, without changing anything. It returns 0 when ready and 3 when not.

The CLI logs each step to the console and to `icocl-log*.txt`.

### Automatically, from the API

When the API starts, it checks the database:

- if the database exists and is complete, the API is ready;
- if not, and the configured data directory contains the data files, the API imports them;
- otherwise the API stays "unavailable" and explains why in its log.

See [Startup, Seeding and Logs](#startup-seeding-and-logs).

### What the Import Does

1. **Read and build** the data set in memory (about 5 seconds). The importer parses all the files and fixes the known data problems: a duplicate record, a missing child, CRLF line endings, `#`-commented untranslated lines, malformed lines, and non-standard language codes. It then computes the derived data: the canonical parent and depth of each notation, the transitive closure, key value trees, and search terms.
2. **Create** the database from `Assets/Schema.pgsql`, using Fusi.DbManager.
3. **Bulk-load** all tables with binary `COPY`, in a single transaction.
4. **Index**: add foreign keys and secondary indexes from `Assets/PostLoad.pgsql`, then `ANALYZE`.
5. **Mark as completed** by writing `import_completed` in `ic_meta`. An interrupted import lacks this row, so it is detected and redone.

## 4. The Database Schema

### Tables

```txt
ic_language ──┐
              │ (language)
ic_key ──< ic_key_value ──< ic_key_value_text / _keyword / _search
   ▲            ▲ parent_id (key value tree)
   │ key_code   │
ic_notation ──< ic_notation_text / _keyword / _search
   │ parent_id (canonical tree)
   ├──< ic_notation_child   (all parent→child edges: the DAG)
   ├──< ic_notation_closure (all ancestor→descendant pairs)
   └──< ic_notation_ref     (cross-references)
ic_keyword_ref (keyword thesaurus)    ic_meta (import info)
```

| table                                       | one row per                                       | main columns                                                                                                                                                                                                       |
| ------------------------------------------- | ------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| `ic_notation`                               | base notation (no key)                            | `notation`; its parts `prefix`, `bracket`, `after`, `template`; `kind` (0 = plain, 1 = placeholder `(...)`, 2 = named); `key_code`; canonical `parent_id`; `depth`; `seq` (source order); `in_tree`; `child_count` |
| `ic_notation_child`                         | parent→child edge                                 | `ordinal` (official order); `is_primary` (canonical edge)                                                                                                                                                          |
| `ic_notation_closure`                       | ancestor→descendant pair, including self          | `distance` (0 = self)                                                                                                                                                                                              |
| `ic_notation_ref`                           | cross-reference                                   | raw `target`; resolved `target_id` and `target_key` (null if dangling)                                                                                                                                             |
| `ic_notation_text`                          | official text (label) of a notation in a language | `text`; `ordinal` (a few notations have two lines)                                                                                                                                                                 |
| `ic_notation_keyword`                       | keyword (index term) of a notation in a language  | `keyword`                                                                                                                                                                                                          |
| `ic_key`                                    | key                                               | `code` (e.g. `25Fk`); `is_q`                                                                                                                                                                                       |
| `ic_key_value`                              | key suffix, i.e. a node of a key tree             | `suffix` (e.g. `12`); `code` (e.g. `25Fk12`); `parent_id`; `depth`; `ordinal`; `kind` (0 = plain, 1 = placeholder, 2 = named, 3 = `q`, unsupported)                                                                |
| `ic_key_value_text`, `ic_key_value_keyword` | text or keyword of a key value                    | as for notations                                                                                                                                                                                                   |
| `ic_notation_search`, `ic_key_value_search` | entry and language                                | `terms`: the normalized text and keywords, matched with `LIKE '%…%'` through trigram indexes                                                                                                                       |
| `ic_keyword_ref`                            | thesaurus reference                               | `source` → `target`; `is_see` (true = "see", false = "see also"); normalized copies of both                                                                                                                        |
| `ic_language`                               | language                                          | `code` (BCP 47); `source_code` (data folder); `name`                                                                                                                                                               |
| `ic_meta`                                   | import property                                   | `name`, `value` (source, date, commit, languages, counts)                                                                                                                                                          |

### Key Concepts

- **The hierarchy is a DAG, not a prefix tree.** For example, `11DD31` has two parents, `11D31` and `11DD3`. Always navigate with `parent_id`, `ic_notation_child` or `ic_notation_closure`, never with `notation LIKE 'X%'`.
- **The canonical path** follows `parent_id` up to a root. This is the breadcrumb that iconclass.org shows.
- **Texts are labels and keywords are search terms.** To display an entry, use `ic_notation_text`; to search, use `ic_notation_search`.
- **Placeholders and templates**: `11H(...)` (kind 1) stands for "any male saint". Its subtree (`11H(...)5`, `11H(...)59`…) is the template used for names that are not in the official list, such as `11H(MY SAINT)59`. The `template` column gives the template of every notation.
- **Keys**: a notation can take a key only when `key_code` is not null. The valid suffixes are the rows of `ic_key_value` with that `key_code` and `kind <> 3`. The key's text is stored under `key_code || suffix`.

### Useful Queries

These queries can be run directly in `psql`.

```sql
-- the canonical path of a notation, with English texts
WITH RECURSIVE p AS (
  SELECT id, parent_id, 0 AS lvl FROM ic_notation WHERE notation = '71H7131'
  UNION ALL
  SELECT n.id, n.parent_id, p.lvl + 1 FROM ic_notation n JOIN p ON n.id = p.parent_id)
SELECT n.notation, t.text
FROM p JOIN ic_notation n ON n.id = p.id
LEFT JOIN ic_notation_text t ON t.notation_id = n.id AND t.language = 'en' AND t.ordinal = 1
ORDER BY p.lvl DESC;

-- the children of a notation, in official order (including doubled-letter variants)
SELECT c.notation, e.is_primary, t.text
FROM ic_notation p
JOIN ic_notation_child e ON e.parent_id = p.id
JOIN ic_notation c ON c.id = e.child_id
LEFT JOIN ic_notation_text t ON t.notation_id = c.id AND t.language = 'en' AND t.ordinal = 1
WHERE p.notation = '11D3'
ORDER BY e.ordinal;

-- the descendants of 7 whose German text or keywords contain "bad"
SELECT n.notation, c.distance
FROM ic_notation_closure c
JOIN ic_notation n ON n.id = c.descendant_id
JOIN ic_notation_search s ON s.notation_id = n.id AND s.language = 'de'
WHERE c.ancestor_id = (SELECT id FROM ic_notation WHERE notation = '7')
  AND c.distance > 0 AND s.terms LIKE '%bad%'
ORDER BY c.distance, n.seq;

-- the first-level keys available for 25F23(LION)
SELECT '25F23(LION)(+' || v.suffix || ')' AS notation, t.text
FROM ic_notation n
JOIN ic_key_value v ON v.key_code = n.key_code AND v.parent_id IS NULL AND v.kind <> 3
LEFT JOIN ic_key_value_text t ON t.key_value_id = v.id AND t.language = 'en'
WHERE n.notation = '25F23(LION)'
ORDER BY v.ordinal;

-- what the thesaurus says about a term
SELECT source, CASE WHEN is_see THEN 'see' ELSE 'see also' END, target
FROM ic_keyword_ref WHERE language = 'en' AND source_norm = 'abaddon';

-- import information
SELECT * FROM ic_meta ORDER BY name;
```

## 5. API Endpoints

All endpoints are `GET` requests under `/api/iconclass`, and all of them return JSON. Identifiers passed in the query string must be **URL-encoded**: in particular, `+` must be written as `%2B`, so `25F(+12)` becomes `25F(%2B12)`. Languages are BCP 47 codes. The default is `en`; `jp` and `cz` are accepted as aliases of `ja` and `cs`. Texts missing in the requested language fall back to English, and each text's `textLanguage` tells which language it actually comes from.

Until the data are ready, every endpoint except `status` returns `503` with a problem description.

### Status

`GET /api/iconclass/status` returns the state of the data:

```json
{
  "name": "Iconclass",
  "state": "Ready",
  "message": "Database ready",
  "since": "2026-11-26T11:35:33Z",
  "metadata": {
    "imported": "…",
    "languages": "cs,de,en,…",
    "notations": "41464",
    "source_commit": "…"
  }
  "isReady": true
}
```

The `state` is one of:

- `Initializing`: startup is still checking the database.
- `Seeding`: the database is being imported.
- `Ready`: the data can be queried.
- `Unavailable`: there is no database and no data files to create it from.
- `Failed`: initialization failed; see `message`.

### Languages

`GET /api/iconclass/languages` returns the imported languages: `[{ "code": "de", "sourceCode": "de", "name": "German" }, …]`.

### Roots

`GET /api/iconclass/roots?language=it` returns the 10 root classes, as lookup entries (see [Lookup](#lookup)):

```json
[{ "notation": "1", "type": "Notation", "text": "Religione e Magia", "textLanguage": "it",
   "distance": 1, "childCount": 5, "hasKeys": false }, …]
```

### Parse

`GET /api/iconclass/parse?id=<ID>&language=<LANG>&wikidata=<BOOL>`

| parameter  | meaning                                                                                                                                                                                     |
| ---------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `id`       | the identifier: single, or a compound joined by `:` (required)                                                                                                                              |
| `language` | the language for texts                                                                                                                                                                      |
| `wikidata` | `true` to show the **Wikidata labels** of Wikidata IDs used as bracket values, e.g. `11H(wd:Q676555)`, in texts. Notations are not changed. If the label cannot be fetched, the ID is shown |

The response is always `200`. Whether the identifier is valid is in the body:

```jsonc
{
  "input": "11 H (wd:Q676555) 59",
  "notation": "11H(wd:Q676555)59",
  "language": "it",
  "isValid": true,
  "text": "santi (Francesco d'Assisi) - stimmatizzazione del santo",
  "notations": [
    {
      "notation": "11H(wd:Q676555)59",
      "base": "11H(wd:Q676555)59",
      "bracket": "wd:Q676555",
      "key": null,
      "keyCode": "11k",
      "isValid": true,
      "error": null,
      "hasChildren": false,
      "text": "santi (Francesco d'Assisi) - stimmatizzazione del santo",
      "segments": [
        {
          "type": "Notation",
          "notation": "1",
          "step": "1",
          "code": "1",
          "text": "Religione e Magia",
        },
        {
          "type": "Notation",
          "notation": "11",
          "step": "1",
          "code": "11",
          "text": "religione cristiana",
        },
        {
          "type": "Notation",
          "notation": "11H",
          "step": "H",
          "code": "11H",
          "text": "santi",
        },
        {
          "type": "Placeholder",
          "notation": "11H(...)",
          "step": "(...)",
          "code": "11H(...)",
          "text": "santi (col NOME)",
        },
        {
          "type": "Name",
          "notation": "11H(wd:Q676555)",
          "step": "(wd:Q676555)",
          "code": "11H(...)",
          "value": "wd:Q676555",
          "valueLabel": "Francesco d'Assisi",
          "isFreeValue": true,
          "text": "santi (Francesco d'Assisi)",
        },
        // …
      ],
    },
  ],
}
```

Segment fields:

- `type`: `Notation`, `Placeholder`, `Name` or `Key`.
- `notation`: the identifier up to this segment, usable for a breadcrumb.
- `step`: what this segment adds. It is null for `isVariant` steps, i.e. doubled letters like `11D3` → `11DD3`.
- `code`: the data entry the segment was resolved from. This is the template for free values, or e.g. `25Fk12` for keys.
- `value` and `valueLabel`: the bracket value or key suffix, and its Wikidata label.
- `text` and `textLanguage`: the text, and the language it comes from.
- `isFreeValue`: true when the bracket value is not an official one.

An invalid identifier has `isValid: false`, an `error`, and the segments of its longest valid part. For example, `71H79999` gives "Notation not found: 71H79999 (longest valid ancestor: 71H7)", with 4 segments.

### Lookup

`GET /api/iconclass/lookup?id=…&text=…&type=…&language=…&sort=…&expandRefs=…&wikidata=…&directOnly=…&pageNumber=…&pageSize=…`

| parameter                | default     | meaning                                                                                                                                                  |
| ------------------------ | ----------- | -------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `id`                     | empty       | the identifier built so far. When empty, the whole tree is searched; with no `text`, the roots are returned                                              |
| `text`                   | empty       | the text typed by the user. It is matched as a substring of the entries' texts and keywords, ignoring case and diacritics, so `lowe` finds `Löwe`        |
| `type`                   | `Notation`  | `Notation` for notations below `id` (the "keywords" of the builder), `Key` for keys applicable to `id`                                                   |
| `language`               | `en`        | the language for texts and matching                                                                                                                      |
| `sort`                   | `Hierarchy` | `Hierarchy`: by distance from `id`, then in tree order. `Relevance`: best matches first (see below)                                                      |
| `expandRefs`             | `false`     | when nothing matches `text`, search the keywords that the thesaurus links it to instead (see below)                                                      |
| `wikidata`               | `false`     | show Wikidata labels for `wd:Q…` bracket values in texts                                                                                                 |
| `directOnly`             | auto        | `true` for direct children only, `false` for all descendants. When not set, children are returned if there is no `text`, and all descendants if there is |
| `pageNumber`, `pageSize` | 1, 20       | the page; `pageSize` is at most 100                                                                                                                      |

The response is a page of entries:

```json
{
  "pageNumber": 1,
  "pageSize": 20,
  "total": 47,
  "pageCount": 3,
  "items": [
    {
      "notation": "71H7",
      "code": "71H7",
      "type": "Notation",
      "value": null,
      "text": "David and Bathsheba (2 Samuel 11-12)",
      "textLanguage": "en",
      "distance": 3,
      "childCount": 8,
      "hasKeys": true,
      "score": null,
      "expandedTerms": null
    }
  ]
}
```

Each entry contains:

- `notation`: **the new identifier if the user picks this entry**. It replaces `id`; do not append it.
- `type`: `Placeholder` means the user may type a value for the bracket (see the example below).
- `childCount` and `hasKeys`: what can still be added below the entry.
- `distance`: how many levels below `id` the entry is.

The lookup returns `400` if `id` is not valid; use `parse` to find out why.

**Relevance** (`sort=Relevance`) ranks the entries in this order:

1. whole-word matches (`bath` in "bath, ritual");
2. matches at the start of a word (`bath` in "Bathsheba");
3. other matches;
4. within each group, by trigram similarity, then by how early the match occurs, then by hierarchy.

Each entry gets a `score` between 0 and 1. Relevance is best for complete words: a partial word like `franc` is ambiguous (France, Francis…), and the hierarchical order is often more useful for it. Without `text`, the order is always hierarchical.

**Thesaurus expansion** (`expandRefs=true`) only takes effect when `text` matches nothing. The text is then looked up in the keyword thesaurus. The keywords it refers to ("see" references first, then "see also") are searched instead, and listed in each entry's `expandedTerms`. For example, `text=abaddon` finds nothing, but expands to `apollyon` and returns 2 entries. The thesaurus exists for en, de, fr, it and fi.

**Free bracket values**: when the current identifier contains a value that is not in the official list, the lookup searches the template subtree and substitutes the value into notations and texts. For example, `id=11H(MY SAINT)&text=stigma` returns `11H(MY SAINT)59` "male saints (MY SAINT) - stigmatization of male saint".

### A Complete Building Session

The following sequence builds "Bathsheba (alone) with David's letter":

```txt
GET roots?language=en                         → user picks "7" Bible
GET lookup?id=7&text=bath                     → user picks "71H7" David and Bathsheba
GET lookup?id=71H7                            → children; user picks "71H71"
GET lookup?id=71H71&text=letter               → user picks "71H713"
GET lookup?id=71H713                          → user picks "71H7131"
GET parse?id=71H7131                          → final breadcrumb and text
```

The next sequence adds a key, then a bracket value:

```txt
GET lookup?id=25F23&text=lion                 → "25F23(LION)"
GET lookup?id=25F23(LION)&type=Key            → "25F23(LION)(+1)" animals used symbolically …
GET lookup?id=25F23(LION)(%2B1)&type=Key      → "25F23(LION)(+12)" heraldic animals
```

```txt
GET lookup?id=11H&text=with name              → "11H(...)" (Placeholder)
user types "MY SAINT"                         → frontend sets id = "11H(MY SAINT)"
GET lookup?id=11H(MY SAINT)&text=stigma       → "11H(MY SAINT)59"
```

See [Iconclass.Api.http](Iconclass.Api/Iconclass.Api.http) for ready-to-run requests.

## 6. Adding the Iconclass API to Your Own API

Iconclass follows the shared data service architecture described in the developer guide of the `Fusi.Api.DataServices` solution (its `DEVELOPER.md`).

### Minimal Setup

Reference the `Iconclass.Api.Controllers` package. It brings in Core, Import and PgSql. Then, in `Program.cs`:

```cs
using Iconclass.Api.Controllers;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// options from the Iconclass section and ConnectionStrings:Iconclass
builder.Services.AddIconclassServices(builder.Configuration);

WebApplication app = builder.Build();
app.MapControllers();   // the Iconclass endpoints are under /api/iconclass
app.Run();
```

`AddIconclassServices` registers:

- `IconclassServicesOptions`;
- the repository (PostgreSQL);
- `IconclassService`;
- the Wikidata label provider (if enabled);
- the seeder (`IconclassSeeder`);
- the shared `IconclassStatus` (also as `DataServiceStatus`);
- the health check `iconclass`;
- the background service that initializes the database, unless `EnableAutoInitialization` is false;
- the controllers, as an MVC application part. No `AddApplicationPart` call is needed.

Calling it more than once has no further effect. The options are validated when you call it: for instance, a missing connection string throws an `InvalidOperationException` at startup.

Your API keeps its own controllers, authentication, CORS and so on. The Iconclass endpoints do not require authorization. If you need it, add a policy to the `api/iconclass` routes, for example with a convention or with endpoint filters in your host.

You can also set the options in code:

```cs
builder.Services.AddIconclassServices(options =>
{
    options.ConnectionString = builder.Configuration.GetConnectionString("Iconclass");
    options.DataDirectory = "/data/iconclass";
    options.StopOnInitializationFailure = false;
});
```

### Options

| option                                                        | default    | meaning                                                                                                                                         |
| ------------------------------------------------------------- | ---------- | ----------------------------------------------------------------------------------------------------------------------------------------------- |
| `ConnectionString`                                            | –          | PostgreSQL connection string **including** the database name (required)                                                                         |
| `DataDirectory`                                               | null       | Iconclass data folder used to seed a missing database                                                                                           |
| `Languages`                                                   | all        | languages to import when seeding                                                                                                                |
| `IncludeShakespeare`                                          | true       | import the Shakespeare scenes when seeding                                                                                                      |
| `EnableAutoInitialization`                                    | true       | check and seed the database on startup. When false, the database is assumed to be ready                                                         |
| `InitializationDelaySeconds`                                  | 0          | wait before initializing                                                                                                                        |
| `InitializationRetryCount`, `InitializationRetryDelaySeconds` | 10, 3      | retries while the database is unreachable (transient errors only)                                                                               |
| `StopOnInitializationFailure`                                 | true       | stop the host if initialization fails                                                                                                           |
| `DefaultLanguage`, `FallbackLanguage`                         | `en`, `en` | languages for texts (set the fallback to null to disable it)                                                                                    |
| `MaxPageSize`                                                 | 100        | the maximum lookup page size                                                                                                                    |
| `MaxExpandedTerms`                                            | 10         | the maximum number of thesaurus terms searched by `expandRefs`                                                                                  |
| `EnableWikidata`                                              | true       | allow clients to request Wikidata labels. When false, `wikidata=true` is ignored and no request ever leaves the server                          |
| `WikidataUserAgent`                                           | generic    | the user agent for Wikidata requests. Wikimedia asks automated clients to identify themselves, so set it to your application's name and contact |
| `RepositoryFactory`                                           | null       | a custom `IIconclassRepository` factory (see below)                                                                                             |

The initialization options are inherited from `DataInitializationOptions`, and are the same for all the data services.

### Binding Options from Configuration

`AddIconclassServices(IConfiguration)` binds the `Iconclass` section, using `ConnectionStrings:Iconclass` when the section has no `ConnectionString`. Empty `DataDirectory` and `WikidataUserAgent` values are treated as not set. An optional delegate can further change the options after binding:

```json
{
  "ConnectionStrings": {
    "Iconclass": "Host=localhost;Username=postgres;Password=postgres;Database=iconclass"
  },
  "Iconclass": {
    "DataDirectory": "/data/iconclass",
    "Languages": ["en", "de", "it"],
    "StopOnInitializationFailure": false,
    "EnableWikidata": true,
    "WikidataUserAgent": "MyApp/1.0 (https://example.org; admin@example.org)"
  }
}
```

```cs
builder.Services.AddIconclassServices(builder.Configuration,
    options => options.MaxPageSize = 50);
```

Every setting can be overridden with environment variables, such as `ConnectionStrings__Iconclass`, `Iconclass__DataDirectory` and `Iconclass__Languages__0`.

In a host integrating several data services, set `StopOnInitializationFailure` to `false`. An Iconclass failure is then logged and reported by its status and health check, and its endpoints return 503, without stopping the host.

### Startup, Seeding and Logs

Initialization runs in the background, so the host starts serving immediately. The Iconclass endpoints return `503` (with a `Retry-After` header while initializing or seeding) until the data are ready. Every step is logged with the `Iconclass:` prefix (category `Fusi.Api.DataServices.DataInitialization.Iconclass`). Configure a console sink, for example Serilog's or the default console logger, to see the steps in `docker logs`:

```txt
[INF] Iconclass: initialization started (PostgreSQL host=db;database=iconclass;username=postgres;password=***; source: /data/iconclass (languages: all))
[WRN] Iconclass: data store not reachable (attempt 1/10): ... Retrying in 3s...
[INF] Iconclass: checking data...
[INF] Iconclass: data not ready: database not found or incomplete (import not completed)
[INF] Iconclass: seeding started
[INF] ... ic_notation_closure: 272633 rows
[INF] ... Building constraints and indexes...
[INF] Iconclass: seeding completed in 00:00:25.5; data ready (import_completed=…, languages=…)
```

At later starts the API logs `Iconclass: data ready (…)` and skips seeding. If the database is missing and no data files are found, it logs a warning that explains how to provide them, and its state is `Unavailable`.

To refresh the data, re-import with `icocl import --force`, or drop the database and restart the API with the new data files.

The health check `iconclass` is Healthy when ready, Degraded while initializing or seeding (HTTP 200 by default), and Unhealthy when unavailable or failed (503). The standalone API maps it to `/health`. In code, you can wait for the data with `await iconclassStatus.WaitUntilReadyAsync(cancel)`.

### Docker

The [Dockerfile](Dockerfile) builds `Iconclass.Api`. The image expects the data folder mounted at `/data/iconclass`:

```yml
services:
  iconclass-db:
    image: postgres:18
    environment:
      POSTGRES_PASSWORD: postgres
    volumes:
      - iconclass-pg:/var/lib/postgresql
  iconclass-api:
    build: .
    ports: ["5299:8080"]
    depends_on: [iconclass-db]
    environment:
      ConnectionStrings__Iconclass: "Host=iconclass-db;Username=postgres;Password=postgres;Database=iconclass"
    volumes:
      - ./iconclass-data:/data/iconclass:ro
volumes:
  iconclass-pg:
```

There is no need for `InitializationDelaySeconds`: retries handle a database that is still starting.

### Using the Service without Controllers

To expose your own endpoints, or to use Iconclass inside your own code, use `IconclassService` directly. After `AddIconclassServices` it is registered in DI. You can also create it by hand:

```cs
await using PgSqlIconclassRepository repository = new(
    "Host=localhost;Username=postgres;Password=postgres;Database=iconclass");
using WikidataLabelProvider wikidata = new(userAgent: "MyApp/1.0");
IconclassService service = new(repository, new IconclassServiceOptions(), wikidata);

IcoParseResult parsed = await service.ParseAsync("25F23(LION)(+12)", "de");
Console.WriteLine(parsed.Text);   // Raubtiere: Löwe (+ Wappentiere)

DataPage<IcoLookupEntry>? page = await service.LookupAsync(new IcoLookupRequest
{
    Id = "7", Text = "bath", Sort = IcoLookupSort.Relevance, PageSize = 10
});
```

To import from code, use `new IconclassImporter(repository, loggerFactory).ImportAsync(dataDir)`.

`IcoNotationSyntax` offers helpers that need no database: `TryNormalize`, `SplitCompound`, `Parse` (into prefix, bracket, after and key) and `Format` (official display spacing).

### Using another Storage

`IconclassService` depends only on `IIconclassRepository`. To use another store, implement the interface, and set `options.RepositoryFactory = sp => new MyRepository(…)`. The import produces a storage-independent `IconclassDataSet`, which your repository receives in `WriteAsync`. Use `PgSqlIconclassRepository` as the reference implementation.

## 7. Working on the Solution

- **Build and test**: `dotnet build Iconclass.slnx` and `dotnet test --solution Iconclass.slnx` (xUnit v3). `Iconclass.PgSql.Test` and the host tests in `Iconclass.Api.Controllers.Test` need a local PostgreSQL server (user and password `postgres`): they import a small synthetic data set into their own `iconclass-test-*` databases, and drop them. The other tests need no database and no network.
- **Versioning**: the version is centralized in `Directory.Build.props` (`IconclassVersion`), and package versions in `Directory.Packages.props`.
- **Packaging**: `.\buildnpub.ps1 -Pack` packs Core, Import, PgSql and Api.Controllers in dependency order. Add `-PushLocal` to add the packages to the local feed, or `-PushNuGet` to push them to NuGet.org.
- **Schema changes**: edit `Iconclass.PgSql/Assets/Schema.pgsql` (tables) and `PostLoad.pgsql` (foreign keys and indexes). Then update the `COPY` column lists in `PgSqlIconclassRepository.WriteData`, and re-import.
- **Local database for testing**: run a disposable `postgres:18` container on a free port, and point the `ConnectionStrings__…` environment variables to it.
