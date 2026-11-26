-- Iconclass database schema (PostgreSQL).
-- Foreign keys and secondary indexes are in PostLoad.pgsql, applied after
-- bulk loading (validating them once is much faster than per-row checks).
-- All IDs are assigned by the importer (Iconclass.Import).

CREATE EXTENSION IF NOT EXISTS pg_trgm;
-- btree_gin allows composite (language, terms) trigram indexes
CREATE EXTENSION IF NOT EXISTS btree_gin;

-- import metadata (name=value); 'import_completed' marks a complete import
CREATE TABLE ic_meta (
  name  varchar(50)  PRIMARY KEY,
  value varchar(1000) NOT NULL
);

-- languages: BCP 47 code + folder code used in the repository
CREATE TABLE ic_language (
  code        varchar(8)  PRIMARY KEY,          -- 'en','de','ja','cs',...
  source_code varchar(8)  NOT NULL UNIQUE,      -- 'en','de','jp','cz',...
  name        varchar(50) NOT NULL
);

-- ---------------------------------------------------------------- keys
CREATE TABLE ic_key (
  code  varchar(16) PRIMARY KEY,                -- '25Fk', '41Cm', '5kq'
  is_q  boolean NOT NULL DEFAULT false          -- the 'q' lists: unsupported
);

-- one row per suffix of a key = one node of the key's sub-tree
CREATE TABLE ic_key_value (
  id          integer     PRIMARY KEY,
  key_code    varchar(16) NOT NULL,
  suffix      varchar(24) NOT NULL,             -- '12', '71(...)', '7q15'
  code        varchar(40) NOT NULL UNIQUE,      -- key_code||suffix: '25Fk12'
  parent_id   integer,
  depth       smallint    NOT NULL,             -- 1 for first-level values
  ordinal     smallint    NOT NULL,             -- order in keys.txt record
  kind        smallint    NOT NULL,             -- 0=plain 1=placeholder
                                                -- 2=named 3=q
  child_count smallint    NOT NULL DEFAULT 0,
  UNIQUE (key_code, suffix)
);

-- ----------------------------------------------------------- notations
CREATE TABLE ic_notation (
  id          integer      PRIMARY KEY,
  notation    varchar(100) NOT NULL UNIQUE,     -- '11H(FRANCIS)59'
  prefix      varchar(16)  NOT NULL,            -- '11H'
  bracket     varchar(100),                     -- 'FRANCIS', '...', NULL
  after       varchar(16)  NOT NULL DEFAULT '', -- '59'
  template    varchar(40)  GENERATED ALWAYS AS
              (CASE WHEN bracket IS NULL THEN notation
                    ELSE prefix || '(...)' || after END) STORED,
  kind        smallint     NOT NULL,            -- 0=plain 1=placeholder
                                                -- 2=named
  key_code    varchar(16),
  parent_id   integer, -- canonical parent
  depth       smallint     NOT NULL,            -- canonical path length
  seq         integer      NOT NULL,            -- order in notations.txt
  in_tree     boolean      NOT NULL DEFAULT true,
  child_count smallint     NOT NULL DEFAULT 0
);

-- all parent→child edges (DAG), field C, in display order
CREATE TABLE ic_notation_child (
  parent_id  integer  NOT NULL,
  child_id   integer  NOT NULL,
  ordinal    smallint NOT NULL,
  is_primary boolean  NOT NULL,
  PRIMARY KEY (parent_id, child_id)
);

-- transitive closure over ALL edges, including self rows (distance 0);
-- the covering PK serves "descendants of X" lookups via index-only scans
CREATE TABLE ic_notation_closure (
  ancestor_id   integer  NOT NULL,
  descendant_id integer  NOT NULL,
  distance      smallint NOT NULL,
  PRIMARY KEY (ancestor_id, descendant_id) INCLUDE (distance)
);

-- cross-references, field R
CREATE TABLE ic_notation_ref (
  notation_id integer      NOT NULL,
  ordinal     smallint     NOT NULL,
  target      varchar(100) NOT NULL,
  target_id   integer,
  target_key  integer,
  PRIMARY KEY (notation_id, ordinal)
);

-- ------------------------------------------------------ texts/keywords
-- official texts (labels) of notations
CREATE TABLE ic_notation_text (
  notation_id integer       NOT NULL,
  language    varchar(8)    NOT NULL,
  ordinal     smallint      NOT NULL,
  text        varchar(1000) NOT NULL,
  PRIMARY KEY (notation_id, language, ordinal)
);

-- keywords of notations
CREATE TABLE ic_notation_keyword (
  notation_id integer      NOT NULL,
  language    varchar(8)   NOT NULL,
  ordinal     smallint     NOT NULL,
  keyword     varchar(250) NOT NULL,
  PRIMARY KEY (notation_id, language, ordinal)
);

-- texts of key values
CREATE TABLE ic_key_value_text (
  key_value_id integer       NOT NULL,
  language     varchar(8)    NOT NULL,
  ordinal      smallint      NOT NULL,
  text         varchar(1000) NOT NULL,
  PRIMARY KEY (key_value_id, language, ordinal)
);

-- keywords of key values
CREATE TABLE ic_key_value_keyword (
  key_value_id integer      NOT NULL,
  language     varchar(8)   NOT NULL,
  ordinal      smallint     NOT NULL,
  keyword      varchar(250) NOT NULL,
  PRIMARY KEY (key_value_id, language, ordinal)
);

-- keyword thesaurus (keyword → keyword, same language)
CREATE TABLE ic_keyword_ref (
  id          integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  language    varchar(8)   NOT NULL,
  source      varchar(250) NOT NULL,            -- KW1
  source_norm varchar(250) NOT NULL,
  is_see      boolean      NOT NULL,            -- true='see', false='see also'
  target      varchar(250) NOT NULL,            -- KW2
  target_norm varchar(250) NOT NULL
);

-- ---------------------------------------------------------------- search
-- one row per (notation, language): normalized text (falling back to
-- English when missing) + keywords, matched with LIKE '%term%' (trigrams)
CREATE TABLE ic_notation_search (
  notation_id integer    NOT NULL,
  language    varchar(8) NOT NULL,
  terms       text       NOT NULL,
  PRIMARY KEY (notation_id, language)
);

-- one row per (key value, language), as above
CREATE TABLE ic_key_value_search (
  key_value_id integer    NOT NULL,
  language     varchar(8) NOT NULL,
  terms        text       NOT NULL,
  PRIMARY KEY (key_value_id, language)
);
