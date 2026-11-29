# Iconclass

- Data repository: <https://github.com/iconclass/data> (the files described here).
- Reference library: <https://github.com/iconclass/code> (`iconclass` Python package by the Iconclass maintainers; the de-facto reference for how notations are resolved).
- Live resolver: `https://iconclass.org/<notation>.json`, e.g. <https://iconclass.org/25F23(LION)(+12).json>, useful to check behavior.

For a practical guide to importing the data, using the API and integrating it into your own API, see [DEVELOPER.md](DEVELOPER.md).

This document describes how Iconclass works internally, as derived from analysis of the data files, of the official scripts (`make_sqlite.py`, `make_index.py`, `make_skos.py` in `iconclass/data`, plus `src/iconclass/__init__.py` in `iconclass/code`) and of the live resolver. Figures refer to the `iconclass/data` snapshot of November 2026.

## ID (Notation)

An **Iconclass identifier** (officially a **notation**) is not a number where digits group into multi-digit values (like `12` meaning twelve). Each step down the hierarchy adds a **segment**, and a segment is almost always a single character. Broader concepts have shorter codes, and every extension to the right narrows the definition. The classical example (texts quoted from `txt/en`):

```txt
7       Bible
71      Old Testament
71H     story of David
71H7    David and Bathsheba (2 Samuel 11-12)
71H71   David, from the roof (or balcony) of his palace, sees Bathsheba bathing
71H713  Bathsheba receives a letter from David
71H7131 Bathsheba (alone) with David's letter
```

When parsing `71H7131`, `12` in a notation is always `1` followed by `2`, never twelve.

The hierarchy, however, is **defined by the data, not by the string**. The parent/child relationships come from the `C` (children) field of `notations.txt`, and a parser must not assume that "prefix = ancestor" or that "length = depth". There are two exceptions to the one-character rule: doubled letters (below) and bracketed text, which is a single segment of any length.

### Notation structure

Every one of the 40,716 notations in `notations.txt` matches this structure, with no exceptions:

| part                                     | content                                                                                         | example            |
| ---------------------------------------- | ----------------------------------------------------------------------------------------------- | ------------------ |
| division                                 | 1 digit `0`-`9` (the 10 roots)                                                                  | `7`                |
| subdivisions                             | digits, one per level                                                                           | `71`               |
| letter (optional)                        | always the **3rd character**: `A`-`Z` **without `J`**, optionally **doubled** (`HH`, `AA`, ...) | `71H`, `11HH`      |
| further levels                           | digits, one per level                                                                           | `71H7131`          |
| bracketed text (optional, at most one)   | `(...)` placeholder or a name/value                                                             | `11H(FRANCIS)`     |
| digits after brackets (optional)         | digits, one per level                                                                           | `11H(FRANCIS)59`   |
| key (optional, at most one, always last) | `(+digits)`                                                                                     | `25F23(LION)(+12)` |

As a regular expression (syntax only; actual validity requires lookup in the data):

```regex
^(?<prefix>[0-9](?:[0-9](?:(?<l>[A-IK-Z])\k<l>?)?[0-9]*)?)
 (?:\((?<bracket>[^()+][^()]*)\)(?<after>[0-9]*))?
 (?:\(\+(?<key>[0-9]+(?:\([^()]+\))?)\))?$
```

The line breaks are for readability only: join the lines before use. Tested against all 40,716 notations and all 1,346,423 keyed expansions in `all_notations.gz`, it matches every one and rejects `25FF(+7q15)` and `…(+12)(+1)`.

Only 6 notations have three digits and no letter: `140`, `210`, `240`, `250`, `470`, `480`. In these, the third digit is `0`, which marks personifications or allegories (Ripa).

### Doubled letters

A doubled letter (`11HH`, `25FF`, `31AA`, `51AA`, `11DD3`, ...) is **one** hierarchical step. Doubling expresses a systematic variant of the undoubled branch. The texts show it with a `- XX -` marker:

```txt
11H     saints                      11HH    female saints
25F     animals                     25FF    fabulous animals ...
25G     plants; vegetation          25GG    fantastic plants, fabulous vegetation
51A     Existence and Modes ...     51AA    Existence and Modes of Existence (opposing concepts)
11D3    Christ as adult             11DD3   Christ as adult - DD - Christ beardless
31A25   postures ... arms and hands 31AA25  postures ... arms and hands - AA - both arms or hands
```

Doubling turns the hierarchy into a **DAG (directed acyclic graph)**: 2,632 notations have more than one parent in the `C` fields. Each doubled node is listed as a child of its _same-branch_ parent and also of its _undoubled twin_:

| node           | parents in `C`               | canonical path (iconclass.org)            |
| -------------- | ---------------------------- | ----------------------------------------- |
| `11HH`         | `11`, `11H`                  | `1 › 11 › 11HH`                           |
| `25FF`         | `25`, `25F`                  | `2 › 25 › 25FF`                           |
| `11DD31`       | `11D31`, `11DD3`             | `1 › 11 › 11D › 11D3 › 11DD3 › 11DD31`    |
| `31AA25`       | `31A25`, `31AA2`             | `… › 31AA › 31AA2 › 31AA25`               |
| `25FF23(LION)` | `25F23(LION)`, `25FF23(...)` | `… › 25FF23 › 25FF23(...) › 25FF23(LION)` |

**Primary (canonical) parent rule**, verified on all multi-parent nodes: prefer the parent that contains the same doubled letter. If no parent does (top-level doubled nodes like `25FF`), take the parent that is _not_ the node's undoubled twin (the notation with the double collapsed, e.g. `25FF` → `25F`). The other parents are secondary links: "see the undoubled equivalent".

So walking `11DD31` character by character gives `1, 11, 11D, 11DD, ...`, and `11DD` does not exist. Segmentation must come from the stored canonical path.

### Spaces

Spaces are display formatting only. The official formatter (`add_space` in the `iconclass/code` tests) groups digits in pairs after the letter, and inside keys:

```txt
43C78611(+3111)       → 43 C 78 61 1 (+31 11)
11HH(AGNES)31(+31)    → 11 HH (AGNES) 31 (+31)
61B2(...)2(+5)        → 61 B 2 (...) 2 (+5)
```

When normalizing input, **remove whitespace outside brackets and inside keys**, but **keep spaces inside bracketed text**, which are significant: `11H(ANTONY ABBOT)351`.

### Bracketed text ("with-names")

Some nodes are **placeholders** written as `(...)` (601 of them, e.g. `11H(...)` "male saints (with NAME)"). They mean that the bracket can be filled with a value. The texts of the placeholders tell what kind of value is expected:

| hint in the placeholder text                                                                                                      | count    |
| --------------------------------------------------------------------------------------------------------------------------------- | -------- |
| `(with NAME)`                                                                                                                     | 430      |
| `(with BOOK CHAPTER:VERSE)`                                                                                                       | 45       |
| `(with NAME of trade or profession)`                                                                                              | 13       |
| `(with NUMBER)`, `(with DATE)`, `(with TITLE)`, `(with NAME of ORIGIN)`, `(with AUTHOR, Title)`, `(with FITZPATRICK number)`, ... | few each |

So bracketed text is **not only proper names**. It can be a biblical reference (`73D271(Jo. 16:13)`), a literary work (`83(OVID, Metamorphoses I:1-20)`), a number, a date, and so on. The characters found in brackets are letters (uppercase by convention for names, mixed case for titles), digits, accented letters, space, and `& ' , - . :`. Never parentheses.

Named entities are **largely part of the official data**:

- 17,054 notations in `notations.txt` contain a filled-in bracket (`11H(FRANCIS)`, `25F23(LION)`, `11D123(ANDREW'S CROSS)`), and they have their own texts in every language.
- Under a placeholder, the official names are listed as children of `X(...)`. A named node has its own sub-tree. Example: `11H(FRANCIS)` has 48 descendants, and 18 of them, like `11H(FRANCIS)591`, exist only for Francis.
- The placeholder also has a **generic template sub-tree** (`11H(...)0` … `11H(...)9`, `11H(...)59` "male saints (with NAME) - stigmatization of male saint").
- **Free values** that are not in the list (e.g. `11H(FOO)59`) are legal. The official resolver replaces the bracket content with `...`, looks up the template node (`11H(...)59`), and substitutes the value in its text: "male saints (FOO) - stigmatization of male saint". Children of the template are rewritten the same way (`11H(...)5` → `11H(FOO)5`).
- The official library also accepts Wikidata IDs as bracketed text, `(wd:Q123)`, and fetches the label from Wikidata.
- Lookup of a named node is exact-string and case-sensitive. Do not auto-uppercase input, because titles are mixed case.

At most one bracketed segment appears per notation (the key aside). After the bracket only digits follow.

### Keys

A key is written `(+digits)` at the **end** of a notation. It adds a "shade of meaning" taken from a small auxiliary sub-tree that is "switched on" for certain branches. Example: `25F23(LION)(+12)` = "beasts of prey, predatory animals: lion (+ heraldic animals)".

How a key is resolved (this is exactly what the official code does):

1. The base notation (everything before `(+`, here `25F23(LION)`) has a `K` field in `notations.txt` that names its **key code**: `K 25Fk`.
2. The suffix (`12`) must be one of the suffixes listed for `25Fk` in `keys.txt`, otherwise the notation is invalid. Keys cannot be validated in isolation.
3. The key's own identifier is **key code + suffix** = `25Fk12`. Its text is looked up in `txt/LANG/txt_LANG_keys.txt` (`25Fk12|heraldic animals`) and its keywords in `kw/LANG/kw_LANG_keys.txt` (`25Fk12|heraldry`).
4. The combined text is `"<base text> (+ <key text>)"`. The combined keywords are base keywords plus key keywords.

Further rules:

- Key suffixes are themselves **hierarchical, one digit per level**: `(+1)` "animals used symbolically" › `(+12)` "heraldic animals". The children of a key are the listed suffixes that extend it by one character. The key choices offered at a node are the 1-character suffixes, e.g. `0` "variant", `1`, `2`, ....
- Only **one key** per notation. `25F23(LION)(+12)(+1)` is not resolved: the live server silently ignores the second key.
- The `K` field is set **explicitly on each notation**, not inherited at runtime. It usually equals the parent's key, but 523 parent→child edges switch key (e.g. `25F3` uses `25Fk`, and its child `25FF3` uses `25FFk`). 17 notations have no key at all: `0`, `1`, `10`, `41B61`, a few named ones.
- Key codes are the branch prefix plus `k`. The exceptions are `41Cm` and `41Cn` (two alternative keys for meals) and the **`q` keys** `5kq`, `25FFkq`, `31A42kq`, `31A44kq`.
- There are 58 key records. 2,875 key values have an English text. Example: `25Fk` has 204 suffixes.
- **`q` suffixes** (e.g. `7q15` in `25FFk`, `34k`, `46Ck`, `47k`) seem to combine a key value with an entry of a `…kq` list (`25FFkq15|neck`). They have no texts and are explicitly **suppressed by every official script** ("Suppress the q of Keys here, this need to be double-checked with JPJB"). The live resolver rejects them (`25FF(+7q15)` → `{}`). **Treat them as unsupported.**
- **Keys with bracketed text** exist in 10 keys (34 suffixes), e.g. `48k71(...)|styles in art ~ prehistoric period (with NAME)`, or `43Ck4(BALL)`. This produces **nested brackets**: `48C(+71(...))` is resolved by iconclass.org. So "brackets are never nested" is true for the notation body, but not inside a key. These suffixes are excluded from `all_notations.gz`. Support them if needed, as a rare case.

### Compound notations (`:`)

Outside the notation grammar, indexers join several notations with a colon, e.g. `14:49G9` in the bibliography. The official library splits on `:` **outside brackets** (since `83(OVID, Metamorphoses I:1-20)` contains colons) and joins the texts with `" : "`. The live server does not resolve compounds. They are a combination of independent notations, not a deeper node.

### Handling Complexity

While a single notation is monohierarchical in intent, works of art frequently contain concepts that overlap multiple categories. Iconclass handles this complexity at the system level rather than inside individual notations, with these methods:

1. **Multiple notations**: an art historian or cataloger assigns several separate notations to an image. For example, a painting of St. Francis preaching to the birds would receive both a religious narrative notation, `11H(FRANCIS)…`, and a nature notation, `25F3` "birds". These may be written as a compound, `A:B`.
2. **Cross-references**: the `R` field of `notations.txt` (6,128 references from 4,113 notations) points to related notations elsewhere in the tree. The targets can contain names and keys (`25F23(LION)` → `25F(+12)`). They map to `skos:related` in the SKOS export.
3. **Keys**: these attach a generic aspect (symbolic use, variant, posture, ...) to a whole branch without multiplying the tree. Expanding all keys gives about 1.35 million notations, against about 41k base nodes.
4. **Doubled letters**: these give systematic variants (female/male, fabulous/real, opposite concept) that are linked to their undoubled twin.

## Data Resources

### Repository layout

| path                                              | content                                                                                                           | used for                      |
| ------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------- | ----------------------------- |
| `notations.txt`                                   | the structure: every base node (no keys), with children, cross-references, key code                               | **core**                      |
| `keys.txt`                                        | key codes and their suffix lists                                                                                  | **core**                      |
| `txt/LANG/txt_LANG_<division>.txt`                | the **official text (description)** of each notation, one per notation                                            | **core**: this is the "label" |
| `txt/LANG/txt_LANG_keys.txt`                      | official texts of key values (`25Fk12`)                                                                           | **core**                      |
| `txt/en/txt_en_shakespeare.txt`                   | 749 extra English texts for Shakespeare scenes, `83(SHAKESPEARE, <play>, Act n, scene n)`                         | optional (text-only nodes)    |
| `kw/LANG/kw_LANG_<division>.txt`                  | **keywords** (index terms) of each notation, many per notation                                                    | search                        |
| `kw/LANG/kw_LANG_keys.txt`                        | keywords of key values                                                                                            | search                        |
| `kw/LANG/kw_LANG_refs.txt`                        | thesaurus cross-references between keywords ("see", "see also")                                                   | search expansion              |
| `all_notations.gz`                                | 2021 snapshot: 1,346,423 notations = every base node × every applicable key suffix (no `q` or bracketed suffixes) | derived, stale; not needed    |
| `bibliography/ic_bibliography.dmp`                | bibliography records (textbase format) citing notations (`IC` field)                                              | out of scope                  |
| `make_sqlite.py`, `make_index.py`, `make_skos.py` | official loaders/exporters (SQLite, FTS index, SKOS N-Triples)                                                    | reference                     |

`<division>` chunks are `0_1`, `2_3`, `4`, `5_6_7_8`, `9`. They are just a split of one big list by first digit and carry no meaning.

Encoding is UTF-8. Line endings are LF in the repository, but a Windows checkout with `core.autocrlf=true` yields CRLF, so loaders must strip `\r`.

### The textbase format

`notations.txt`, `keys.txt`, `kw_LANG_refs.txt` and the bibliography share the same "textbase" record format:

- Records are separated by a line containing only `$`.
- Each line is `FIELD value`. The field name runs up to the first space.
- A line starting with `;` and a space is **another value of the field on the previous line** (multi-valued field).
- Lines starting with `#` are comments.

```txt
N 1
C 10
; 11
; 12
$
```

This is `{ "N": "1", "C": ["10", "11", "12"] }`.

The line-based text files (`txt_*`, `kw_*` except refs) use `NOTATION|text`, one per line. Lines starting with `#` are skipped. In the partially translated languages (`es`, `fi`, `hu`, `nl`, `pl`, `zh`) they mark **untranslated entries** and usually carry the English text, e.g. `#51A|Existence and Modes of Ex…`. Lines that do not split into exactly 2 parts on `|` are ignored by the official loaders. There are 10 malformed lines with no `|`: 5 in `kw/nl` (e.g. `43A1411` in `kw_nl_4.txt`) and 5 in `kw/pt`.

### Notations File (`notations.txt`)

This file defines the **structure**: 40,716 base notations, one record each. It does not contain keyed notations.

| field | multi | meaning                                                                                                 |
| ----- | ----- | ------------------------------------------------------------------------------------------------------- |
| `N`   | no    | the notation, e.g. `11H(FRANCIS)`                                                                       |
| `C`   | yes   | **children**, in display order. This is the only source of the hierarchy                                |
| `R`   | yes   | cross-references (related notations; may include names and keys)                                        |
| `K`   | no    | **key code** applicable to this notation (FK to `keys.txt`)                                             |
| `T`   | –     | appears once (`83(OVID, Metamorphoses VII:453-500)` → `T 97DD16`). Undocumented, ignored by all scripts |

The 10 roots `0`-`9` are not children of anything (the scripts add a virtual root `ICONCLASS`).

Data-quality issues a loader must tolerate:

- One duplicate record, `31AA22624`, appears twice and only the first has `C`. Merge the fields rather than overwrite.
- One child, `25GG31(HAWTHORN)`, has no record.
- 79 `R` targets do not exist as base nodes. Most are keyed (`25F(+12)`) or named; a few are typos (`61D(..)`).
- `25GG3(...)` has 4 parents. This is an anomaly, but the primary-parent rule still picks `25GG3`.

### Keys File (`keys.txt`)

This file defines which **suffixes** exist for each key code. The `;` lines continue the **`S` field**, not `K`. So **`S` is not a "scope"**: it is the list of **suffixes**, and its first value happens to be on the `S` line.

```txt
K 11k
S 0
; 1
; 11
; 111
; 12
...
$
K 12k
S 0
$
```

This reads as key `11k` with suffixes `[0, 1, 11, 111, 12, …]`, and key `12k` with the single suffix `[0]`. The full identifier of a key value is code + suffix (`11k1`), and it is the ID used in `txt_LANG_keys.txt` (`11k1|Holy Trinity`) and `kw_LANG_keys.txt` (`11k1|Trinity`). In a notation it is written with the suffix only: `11(+1)` "Christian religion (+ Holy Trinity)".

Four key codes (`25FFkq`, `31A42kq`, `31A44kq`, `5kq`) are never referenced by a `K` field. They are the `q` lists described [above](#keys).

### Text Files (`txt`)

These are the **official descriptions** (one per notation per language) and they are what iconclass.org displays as the label. Examples: `71H|story of David`, `25F23(LION)|beasts of prey, predatory animals: lion`, `11H(...)59|male saints (with NAME) - stigmatization of male saint`. The maximum length is about 500 characters, so labels can be long sentences.

A few notations have 2 text lines in a language: 4 in de, fr and it; 1 in en. `make_index.py` joins them with `\n`, while `iconclass/code` keeps the last one. Keep both, ordered.

### Keywords Files (`kw`)

Keywords are **index terms**, not labels: several per notation (about 85k lines for 35k notations in English), short (≤ 64 chars, except cz ≤ 180), often generic (`10|symbol`, `11A2|divine`, `71H7|Samuel-2 11-12`). Each line has one `notation|keyword`, and multiple keywords for the same notation appear on multiple lines. About 6,000 notations have no keywords, while nearly all have a text. There are about 1,300 exact duplicate lines, which should be removed on import.

- `kw_LANG_<division>.txt` holds the keywords of base notations.
- `kw_LANG_keys.txt` holds the **keywords of key values**, with the same format and the same IDs as `txt_LANG_keys.txt` (`25Fk12|heraldry`). This is how it relates to the chunked lists: it is the same kind of list, for the key sub-trees instead of the main tree. It exists only for en, de, fr and it.
- `kw_LANG_refs.txt` is a small **thesaurus of keywords**, in textbase format, with fields `KW1` (from), `REF` (relation) and `KW2` (to):

  ```txt
  KW1 Abaddon
  REF see
  KW2 Apollyon
  $
  KW1 abandoning
  REF see also
  KW2 exposing
  $
  ```

  - `REF see`: `KW1` is a **non-preferred** (entry) term and `KW2` is the preferred one. In en, about 1,500 of these `KW1` terms are **not keywords at all**: they exist only to redirect. Searching `Abaddon` should run the search for `Apollyon`.
  - `REF see also`: `KW1` and `KW2` are both keywords, and the relation means "related term". It is useful for suggestions, not for substitution.
  - `KW2` is virtually always an existing keyword (4,888 of 4,889 in en).
  - These refs relate **keywords to keywords**, in the same language. They are not aliases of key labels or texts.
  - Refs exist for en (4,889), de, fr, it and fi. The fr file contains one empty record.

### Languages

Folder codes are **not all BCP 47**. Map `cz` → `cs` and `jp` → `ja`. The Czech text files are also named `text_cz_*.txt` rather than `txt_cz_*`, so the official `make_sqlite.py`, which filters on `txt_`, silently skips them.

| folder | BCP 47 | texts (`txt`, uncommented)        | key texts | keywords        | key keywords | kw refs |
| ------ | ------ | --------------------------------- | --------- | --------------- | ------------ | ------- |
| en     | en     | 40,711 + 749 Shakespeare          | 2,875     | 34,735          | ✓            | ✓       |
| de     | de     | 40,687                            | 2,875     | 34,823          | ✓            | ✓       |
| fr     | fr     | 40,686                            | 2,874     | 34,753          | ✓            | ✓       |
| it     | it     | 40,682                            | 2,875     | 34,750          | ✓            | ✓       |
| pt     | pt     | 40,409                            | 2,876     | 34,730          | –            | –       |
| jp     | **ja** | 40,537                            | 2,875     | –               | –            | –       |
| cz     | **cs** | 40,672 (≈ 9,500 still in English) | –         | 34,734          | –            | –       |
| es     | es     | 11,800                            | 3         | 34,649          | –            | –       |
| fi     | fi     | 13,671                            | 3         | 34,512          | –            | ✓       |
| zh     | zh     | 6,709                             | 3         | 0 (files empty) | –            | –       |
| nl     | nl     | 1,901                             | 25        | 34,647          | –            | –       |
| pl     | pl     | 1,493                             | 617       | –               | –            | –       |
| hu     | hu     | 288                               | –         | –               | –            | –       |

The official library only packages en, de, fr, it, pt and jp. A UI should fall back to English when a text is missing in the requested language.

### Official scripts

- **`make_sqlite.py`** (run by the GitHub release workflow): loads `notations` (notation, children and refs joined by `|`, key), `keys` (one row per code+suffix) and `texts` (`ref`, `type` 0 = txt / 1 = kw, `language`, `text`), with notations and key values sharing a single ID space for `texts.ref`. Limitations: it misses `text_cz_*`, inserts the duplicate `31AA22624` twice, keeps the unsupported `q` suffixes, and stores children and refs as `|`-joined strings.
- **`make_index.py`**: builds an SQLite FTS5 index of _every_ notation × key (the same set as `all_notations.gz`), indexing for each notation the text and keywords of **all its parts**. A notation is searchable by the words of its ancestors. `get_parts()` splits a notation into its cumulative prefixes, character by character. That is a simplification which ignores doubled letters.
- **`make_skos.py`**: exports SKOS. `C` becomes `skos:narrower`/`broader`, `R` becomes `skos:related`, and each key adds a `narrower` chain `X › X(+1) › X(+12)`. Labels are `"<text> (+ <key text>)"`.
- **`iconclass/code`**: the reference resolver. It handles templates for free names, key validation, key children, paths, `:` compounds and Wikidata names (see the [algorithm](#reference-resolution-algorithm)).

### Reference resolution algorithm

This is how a notation string resolves to a node, its text and its path, following `iconclass/code` and the live server:

1. **Normalize**: remove whitespace outside brackets and inside keys. Split compounds on `:` outside brackets, and resolve each part independently.
2. **Split** `base` / `key` at `(+`.
3. **Find the base node**: an exact match in `notations.txt`. If it is not found and the base contains a bracket with a value other than `...`, replace the value with `...` and look up the **template**. Remember the value.
4. **Text**: the text of the node. When a template was used, substitute the placeholder group in the template text with `(VALUE)`. The official code uses the regex `\([\w ]+?\)` on the first match. That is fragile: it fails for `(with BOOK CHAPTER:VERSE)` and would hit an earlier parenthesis such as `(symbolic)`. Prefer replacing the `(with …)` group that comes from the placeholder's own text.
5. **Key**: require that the node has `K`, and that the suffix is in that key's list without `q`. The key text is `txt[K + suffix]`, and the display text is `"<base text> (+ <key text>)"`.
6. **Path**: the canonical ancestor chain via primary parents (for templates, the template's chain with the value substituted), followed by the key chain `(+1)`, `(+12)`, ....
7. **Children**: for a non-keyed notation, the `C` list (with the value substituted for templates) followed by the 1-character key suffixes as `X(+d)`. For a keyed notation, the key suffixes one character longer.

## Database

The PostgreSQL schema represents everything needed to parse, validate, describe and build notations in any language. It is defined in two embedded scripts of `Iconclass.PgSql`:

- [Assets/Schema.pgsql](Iconclass.PgSql/Assets/Schema.pgsql): tables, primary keys and unique constraints. These are created together with the database.
- [Assets/PostLoad.pgsql](Iconclass.PgSql/Assets/PostLoad.pgsql): foreign keys, secondary indexes and `ANALYZE`, applied **after** the bulk load. Validating each foreign key once, and building each index once, is much faster than checking and maintaining them for every row. A full import of all 13 languages takes about 30 seconds.

Design choices:

- **Integer IDs assigned by the importer** are used for notations and key values, so that all derived data (closure, edges, texts) can be computed in memory and bulk-loaded with binary `COPY`. The notation string stays unique.
- The DAG is stored as an **edge table** (`ic_notation_child`: all parents, ordered, with a primary flag) plus a **closure table** (`ic_notation_closure`, about 270k rows) for "search below the current node". The hierarchy is _not_ prefix-based: prefix matching on `11D3` misses `11DD3…`. The closure primary key is `(ancestor_id, descendant_id) INCLUDE (distance)`, so subtree lookups are index-only scans.
- Each node stores its **canonical parent**, **depth** (canonical path length), **kind** (plain, placeholder or named), **key code** and **child count**, so that parsing needs no extra joins.
- **Texts and keywords are kept separate**. Texts are the labels; keywords and the keyword thesaurus are for search.
- Search uses **one precomputed row per (entry, language)** (`ic_notation_search`, `ic_key_value_search`). It holds the entry's normalized text and keywords, normalized by `IcoTextNormalizer`: lowercase, no diacritics, folded quotes. When a text is missing in a language, the English text is used, so that untranslated entries can still be found. It is matched with `LIKE '%term%'` through a **composite trigram GIN index on `(language, terms)`**, which needs the `pg_trgm` and `btree_gin` extensions. Normalization happens in C# at import and at query time, which avoids non-immutable `unaccent()` in indexes.
- `ic_meta` stores import metadata. Its `import_completed` row is written last, so an interrupted import is detected as "not ready" and redone.

Measured on the full data with PostgreSQL 18 (Docker, laptop): a text search below a division takes about 7 ms (`1`, `fran`); a whole-tree search for a frequent substring takes about 40 ms; a page query with text joins takes about 12 ms; parsing is 2–3 indexed queries.

Changes compared with the earlier draft of this schema:

| draft | now | why |
| --- | --- | --- |
| identity IDs | IDs assigned by the importer | closure and edges are computed in memory and bulk-loaded |
| `*_norm` columns on texts and keywords | `ic_notation_search` / `ic_key_value_search` | one trigram index, and one join, per lookup |
| `kind varchar` | `kind smallint` (enum value) | compact; maps directly to `IcoNotationKind` / `IcoKeyValueKind` |
| – | `kind`, `child_count` on `ic_notation`; `child_count` on `ic_key_value` | no `EXISTS` subqueries for "has children" |
| `ref_type` varchar | `is_see` boolean | only two values exist |
| – | `ic_meta` | readiness detection and import info |
| FKs and indexes inline | FKs and indexes in `PostLoad.pgsql` | the import is more than 2× faster and avoids timeouts |

Import notes, all implemented in `IconclassDataReader`:

- The duplicate record `31AA22624` is merged.
- `#` lines and lines that are not `x|y` are skipped, and `\r` is stripped.
- `cz` and `jp` are mapped to `cs` and `ja`, and `text_cz_*` files are read too.
- `q` suffixes are stored with `kind=3` and never offered.
- Shakespeare scenes are inserted as `in_tree=false` nodes. They are attached to their play node, `83(SHAKESPEARE, <play>)`; the 47 whose play is missing are attached to `83(...)`.
- Dangling refs are kept with `target_id NULL`.
- The missing child `25GG31(HAWTHORN)` is skipped.

The bibliography is not modeled. It could later become a `notation ↔ reference` table.

## Solution

| project | content |
| --- | --- |
| `Iconclass.Core` | storage-independent models (`IcoNode`, `IcoKeyValue`, `IcoSegment`, `IcoParsedNotation`, `IcoLookupEntry`…), the notation syntax (`IcoNotationSyntax`: normalization, grammar, compounds, formatting), text normalization, the repository interface `IIconclassRepository`, and `IconclassService`, which holds all the parsing and building logic on top of the interface |
| `Iconclass.Import` | reading the data files (`TextbaseReader`, `IconclassDataReader`), the graph algorithms (`IconclassGraph`: primary parent, depth, closure) and `IconclassImporter`. It produces a complete `IconclassDataSet` and is shared by the CLI and the API |
| `Iconclass.PgSql` | `PgSqlIconclassRepository`: database creation via `Fusi.DbManager.PgSql`, bulk load via binary `COPY`, and read and lookup queries via Npgsql |
| `Iconclass.Api.Controllers` | the reusable API module: `IconclassController`, `AddIconclassServices`, and the startup initialization and seeding service |
| `Iconclass.Api` | the API host (Serilog console logging, CORS, OpenAPI and Scalar) |
| `icocl` | the CLI tool: `import`, `parse`, `lookup` |
| `Iconclass.Core.Test`, `Iconclass.Import.Test` | unit tests (xUnit v3) |

The version is centralized in `Directory.Build.props`, and package versions in `Directory.Packages.props`. `buildnpub.ps1` packs the library projects in dependency order (`Core`, `Import`, `PgSql`, `Api.Controllers`) and optionally pushes them:

```ps1
.\buildnpub.ps1 -Pack              # pack only
.\buildnpub.ps1 -Pack -PushLocal   # pack and add to the local feed (C:\Projects\_NuGet)
.\buildnpub.ps1 -Pack -PushNuGet   # pack and push to NuGet.org
```

## Parsing ID

Parsing returns all the segments of an identifier with their texts in the requested language. It is implemented in `IconclassService.ParseAsync`.

### Parsed model

`IcoParseResult`:

- `input`: the identifier as received.
- `notation`: the normalized identifier.
- `language`: the language requested.
- `error`: an error which prevented normalization, e.g. unbalanced brackets.
- `notations`: one `IcoParsedNotation` per notation. There are several for `:` compounds.
- `isValid`: true when every notation is valid.
- `text`: the full text, with the texts of the notations joined by `" : "`.

`IcoParsedNotation`:

- `notation`: the normalized notation, e.g. `11H(ANTONY ABBOT)351`.
- `base`, `bracket`, `key`: its syntactic parts, e.g. `25F23(LION)`, `LION`, `12`.
- `keyCode`: the key applicable to the base, e.g. `25Fk`. When it is null, no key can be appended.
- `isValid` and `error`: when the notation is invalid, `segments` still holds the segments of its **longest valid ancestor**, so that a UI can show where the problem starts.
- `text`: the full text, composed like the official one: `"base text (+ key text)"`.
- `hasChildren`: whether something can be appended below it.
- `segments`: the list of `IcoSegment`.

`IcoSegment`:

- `type`: `Notation`, `Placeholder` (`(...)`), `Name` (official or free bracket value) or `Key`.
- `notation`: the full notation up to and including this segment, e.g. `71H`, or `25F23(LION)(+12)`.
- `code`: the data entry the segment was resolved from. This is the node notation (e.g. `11H(...)59` for a free value resolved through the template) or the full key code (e.g. `25Fk12`).
- `step`: the characters this segment adds, e.g. `H`, `HH`, `(FRANCIS)` or `2`. It is null for doubled-letter variant steps.
- `value`: the bracket value, or the key suffix.
- `text` and `textLanguage`: the text, and the language it actually came from (which differs on fallback).
- `isVariant`: true for a doubled-letter twin step, e.g. `11D3` → `11DD3`.
- `isFreeValue`: true when the segment depends on a bracket value that is not in the official data.

### Algorithm

1. **Normalize** (`IcoNotationSyntax.TryNormalize`): remove whitespace outside brackets and inside keys; collapse and trim whitespace inside bracketed text; uppercase letters outside brackets. Unbalanced, empty or nested brackets are errors; nesting is allowed only for a name inside a key.
2. **Split compounds** on `:` outside brackets, and parse each part independently.
3. **Parse the syntax** with the [notation grammar](#notation-structure), which yields `prefix`, `bracket`, `after` and `key`. Invalid syntax gets a specific message: more than one key, a key not at the end, `q` keys, or the letter `J`. The segments of the base are still returned when they can be resolved.
4. **Resolve the base node.** Look for an exact match first; otherwise, when the bracket holds a value, look for the **template** `prefix(...)after`, which marks the value as free. Both candidates are fetched in a single query.
5. If the base is not found, find the **longest valid ancestor**. Every prefix candidate is fetched in a single query and the longest match is kept. Return its segments with the error.
6. **Canonical path**: one recursive query on `parent_id`, from the root down to the node, with texts in the requested language, falling back to English. Each path node becomes a segment:
   - The step is the suffix added to the previous notation. Doubled-letter steps are flagged as variants.
   - For a placeholder, the step is `(...)`. An official name that follows it gets the step `(NAME)`.
   - With a **free value**, the placeholder segment is followed by a synthetic `Name` segment, e.g. `11H(FOO)` "male saints (FOO)". The following template nodes get the value substituted both in their notation (`11H(...)59` → `11H(FOO)59`) and in their text. In the text, the placeholder's hint group (its last parenthesized group, e.g. `(with NAME)` or `(mit NAMEN)`) becomes `(FOO)`.
7. **Key**: the base node must have a key code. The key path is fetched with one recursive query (e.g. `25Fk1` › `25Fk12`). A key suffix with a free bracket value is resolved through its template, e.g. `71(MAGDALENIAN)` via `71(...)`. A missing suffix, or one containing `q`, is an error. Key segments are appended, and the text becomes `"<base text> (+ <key text>)"`.

### Example

`GET /api/iconclass/parse?id=25F23(LION)(%2B12)&language=en` returns the following, shortened:

```json
{
  "input": "25F23(LION)(+12)",
  "notation": "25F23(LION)(+12)",
  "language": "en",
  "isValid": true,
  "text": "beasts of prey, predatory animals: lion (+ heraldic animals)",
  "notations": [{
    "notation": "25F23(LION)(+12)", "base": "25F23(LION)", "bracket": "LION",
    "key": "12", "keyCode": "25Fk", "isValid": true, "hasChildren": false,
    "segments": [
      { "type": "Notation",    "notation": "2",                "step": "2",      "text": "Nature" },
      { "type": "Notation",    "notation": "25",               "step": "5",      "text": "earth, world as celestial body" },
      { "type": "Notation",    "notation": "25F",              "step": "F",      "text": "animals" },
      { "type": "Notation",    "notation": "25F2",             "step": "2",      "text": "mammals" },
      { "type": "Notation",    "notation": "25F23",            "step": "3",      "text": "beasts of prey, predatory animals" },
      { "type": "Placeholder", "notation": "25F23(...)",       "step": "(...)",  "text": "beasts of prey, predatory animals (with NAME)" },
      { "type": "Name",        "notation": "25F23(LION)",      "step": "(LION)", "value": "LION", "text": "beasts of prey, predatory animals: lion" },
      { "type": "Key",         "notation": "25F23(LION)(+1)",  "step": "1",      "code": "25Fk1",  "text": "animals used symbolically" },
      { "type": "Key",         "notation": "25F23(LION)(+12)", "step": "2",      "code": "25Fk12", "text": "heraldic animals" }
    ]
  }]
}
```

Other verified cases:

- `11DD31` gives `1 › 11 › 11D › 11D3 › 11DD3` (variant) `› 11DD31`.
- `11 H (ANTONY ABBOT) 35 1` is normalized to `11H(ANTONY ABBOT)351`.
- `11H(FOO)59` gives "male saints (FOO) - stigmatization of male saint", also in German.
- `48C(+71(MAGDALENIAN))` gives "the arts; artists (+ styles in art ~ prehistoric period (MAGDALENIAN))".
- `71H79999` is invalid, with the segments of `71H7`.
- `10(+1)` is invalid, because `10` accepts no keys.
- `14:49G9` gives two notations.

## Building ID

The builder lets users assemble an identifier step by step, with lookup at each step. Every step produces a **complete, valid identifier**, and users can stop at any time.

### Frontend flow

1. **Pick a root class.** `GET roots?language=xx` returns the 10 divisions with their texts. The current ID becomes the picked notation, e.g. `7`.
2. **Add a segment.** The user chooses what to look for:
   - **Notation** ("keyword"): `GET lookup?id=<current>&type=Notation&text=<typed>&language=xx&pageNumber=n&pageSize=m`.
     - With no text, it returns the **direct children** in their official order.
     - With text, it returns **all descendants** whose text or keywords contain it. They are ordered by distance, then by tree order, so the closest matches come first. Users can jump several levels at once, e.g. typing "bath" under `7` finds `71H7` "David and Bathsheba" at distance 3.
     - `directOnly` overrides this default.
   - **Key**: `GET lookup?id=<current>&type=Key&text=…`. With no text it returns the first-level key values; when the current ID already has a key, it returns the children of that key value. With text it returns all matching key values of the key.
3. **Pick an entry.** Each entry's `notation` is the **new current ID**: it replaces the current one, it is not appended to it. The entry also says:
   - `type`: a `Placeholder` means that a value can be entered for the bracket (see below).
   - `childCount`: how much more can be added below it.
   - `hasKeys`: whether a key can be appended.
   - `distance`: how many levels it is below the current ID.
4. **Enter a free bracket value.** When the current ID, or a picked entry, is a placeholder such as `11H(...)`, the user can either pick an official name listed under it, or type a value. The value must not contain parentheses, and whitespace is trimmed and collapsed. The frontend replaces `(...)` with `(VALUE)`, and can call `parse` to show the result, e.g. "male saints (FOO)". Lookups below `11H(FOO)` continue in the template sub-tree; the server substitutes the value into the returned notations and texts. The placeholder text supplies a prompt, e.g. "with NAME", "with BOOK CHAPTER:VERSE" or "with NUMBER".
5. **Repeat** from step 2 until the user is done, or until nothing more can be added: `childCount` = 0 and no keys. Once a key has been appended, only that key can be refined; a notation lookup then returns an empty page.

The ID being built can always be shown fully decoded with `parse`, including the text of each segment.

### Lookup semantics

- Matching is case- and diacritics-insensitive, and finds the typed text **anywhere** in the entry's text and keywords (`LIKE '%text%'`). Untranslated entries are matched by their English text.
- Results are paged: they come as a `DataPage<IcoLookupEntry>` with `pageNumber`, `pageSize`, `total`, `pageCount` and `items`. The page size is at most 100, configurable.
- An invalid current ID returns 400. Use `parse` to get the details.
- When the current ID is a compound (`A:B`), only the last notation is being built. The results' notations are prefixed with `A:`.
- **Sort order** (`sort`):
  - `Hierarchy` (the default) orders by distance from the current ID, then by tree order.
  - `Relevance` orders whole-word matches first, then matches at the start of a word, then other matches. Within each group it uses the pg_trgm `strict_word_similarity`, then how early the match occurs, then the hierarchy. Each entry gets a `score` between 0 and 1.
- **Thesaurus expansion** (`expandRefs`): when the text matches nothing, it is looked up in `ic_keyword_ref`. The keywords it refers to ("see" references first, then "see also", at most `MaxExpandedTerms`) are searched instead, and returned in each entry's `expandedTerms`. For example, `abaddon` expands to `apollyon`.
- **Wikidata labels** (`wikidata`, also on `parse`): a free bracket value of the form `wd:Q123` is shown with its Wikidata label in texts, e.g. "santi (Francesco d'Assisi)", while notations keep the ID. Labels are fetched from the Wikidata API in the requested language, falling back to English, and cached in memory. If a label is not available, the ID is shown. The host can disable this with `EnableWikidata`.

## API

The endpoints are provided by `Iconclass.Api.Controllers` under `api/iconclass`. All of them use `GET`, and IDs in queries must be URL-encoded (`+` = `%2B`):

| endpoint | parameters | returns |
| --- | --- | --- |
| `status` | – | `{ name, state, message, since, metadata, isReady }`; `state` = `Initializing`, `Seeding`, `Ready`, `Unavailable` or `Failed`. Always available |
| `languages` | – | the available languages (`code`, `sourceCode`, `name`) |
| `roots` | `language` | the 10 root classes (`IcoLookupEntry[]`) |
| `parse` | `id`, `language`, `wikidata` | `IcoParseResult` |
| `lookup` | `id`, `text`, `type` (`Notation` or `Key`), `language`, `sort` (`Hierarchy` or `Relevance`), `expandRefs`, `wikidata`, `directOnly`, `pageNumber`, `pageSize` | `DataPage<IcoLookupEntry>`; 400 for an invalid `id` |

All the data endpoints return **503** with a problem description until the data are ready. See [Iconclass.Api.http](Iconclass.Api/Iconclass.Api.http) for examples, and `/scalar` for the interactive API reference.

### Adding the Iconclass API to another API

Reference the `Iconclass.Api.Controllers` package. Then, in `Program.cs`:

```cs
// options from the Iconclass section and ConnectionStrings:Iconclass
builder.Services.AddIconclassServices(builder.Configuration);

// or in code
builder.Services.AddIconclassServices(options =>
{
    options.ConnectionString = builder.Configuration.GetConnectionString("Iconclass");
    options.DataDirectory = "/data/iconclass";   // seed from here if needed
});
// ...
app.MapControllers();
```

`AddIconclassServices` registers the repository (PostgreSQL by default, or `options.RepositoryFactory` for a custom one), the `IconclassService`, the seeder, the status, the `iconclass` health check, the controllers (as an application part) and the initialization service, following the shared data service architecture (`Fusi.Api.DataServices`; see [DEVELOPER.md](DEVELOPER.md#6-adding-the-iconclass-api-to-your-own-api)). The options are:

| option | default | meaning |
| --- | --- | --- |
| `ConnectionString` | – | PostgreSQL connection string including the database name (required unless `RepositoryFactory` is set) |
| `DataDirectory` | null | directory with the Iconclass data files (a copy of `iconclass/data`) used to seed the database |
| `Languages` | all | languages to import when seeding (English is always imported) |
| `IncludeShakespeare` | true | import the text-only Shakespeare scenes |
| `EnableAutoInitialization` | true | check, and if needed seed, the database on startup |
| `InitializationDelaySeconds` | 0 | delay before initialization |
| `InitializationRetryCount`, `InitializationRetryDelaySeconds` | 10, 3 | retries while the database is unreachable |
| `StopOnInitializationFailure` | true | stop the application if initialization fails |
| `DefaultLanguage`, `FallbackLanguage` | `en`, `en` | languages for texts |
| `MaxPageSize` | 100 | maximum lookup page size |
| `MaxExpandedTerms` | 10 | maximum number of thesaurus terms searched by `expandRefs` |
| `EnableWikidata` | true | allow the `wikidata` parameter (labels fetched from the Wikidata API) |
| `WikidataUserAgent` | generic | user agent for Wikidata requests; set it to identify your application |

### Startup and seeding

On startup the initialization service runs in the background and logs each step to the console, prefixed with `Iconclass:`:

1. Wait `InitializationDelaySeconds`, if set (usually not needed), then check the database. Transient connection failures are retried.
2. If the database exists and `import_completed` is present, the API is **ready**.
3. Otherwise, if `DataDirectory` contains the data files, the database is **(re)created and seeded**. A database is recreated only if all its tables are Iconclass tables: a database with other tables (e.g. a wrong connection string) is never dropped. The progress of each step and table is logged, e.g. `ic_notation_closure: 272633 rows`. The API becomes ready when seeding is complete, after about 30 seconds.
4. Otherwise the state is **unavailable**: a warning explains how to provide the data, and the endpoints return 503.

In the host `Iconclass.Api`, the settings come from `appsettings.json` and can be overridden by environment variables:

- `ConnectionStrings__Iconclass`
- `Iconclass__DataDirectory`
- `Iconclass__Languages__0` (and further indexes)
- `Iconclass__StopOnInitializationFailure`, and the other options under `Iconclass__`

### Docker

The [Dockerfile](Dockerfile) builds the API. It expects the data files in `/data/iconclass`:

```yml
services:
  iconclass-db:
    image: postgres:18
    environment:
      POSTGRES_PASSWORD: postgres
  iconclass-api:
    image: iconclass-api
    ports: ["5299:8080"]
    depends_on: [iconclass-db]
    environment:
      ConnectionStrings__Iconclass: "Host=iconclass-db;Username=postgres;Password=postgres;Database=iconclass"
    volumes:
      - ./iconclass-data:/data/iconclass:ro   # git clone https://github.com/iconclass/data
```

Use `docker logs iconclass-api` to see whether the database was found or seeded, and how long seeding took.

## CLI (icocl)

The connection string template is `ConnectionStrings:Default` in `appsettings.json`, where `{0}` stands for the database name. It can be overridden with the `ConnectionStrings__Default` environment variable.

```sh
# import into a missing or incomplete database; a ready one is left untouched
# unless --force is set (which recreates it); all languages unless -l is used
icocl import D:\data\iconclass -d iconclass [-l en -l de] [--no-shakespeare] [--force]

# show whether the database is ready, and its metadata
icocl info -d iconclass

# parse an ID, showing its segments
icocl parse "25F23(LION)(+12)" -l fr

# look up like the builder: children, text search, keys, paging
icocl lookup 7 -t bath -s 10 -p 2
icocl lookup "25F23(LION)" -k
icocl lookup 7 -t bath -r          # sort by relevance
icocl lookup "" -t abaddon -x      # extend via the keyword thesaurus
icocl parse "11H(wd:Q676555)59" -w -l it   # show Wikidata labels
```

## Open Points

- **Shakespeare scenes** whose play node is missing are attached to `83(...)`.
- **Thesaurus coverage**: `expandRefs` relies on `kw_LANG_refs.txt`, which exists only for en, de, fr, it and fi. Other languages get no expansion.
- **Relevance and partial words**: relevance ranking is designed for complete words. For a partial word such as `franc`, the hierarchical order may be more useful.
