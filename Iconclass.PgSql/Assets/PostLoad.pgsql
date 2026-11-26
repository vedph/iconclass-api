-- Iconclass foreign keys and secondary indexes, applied after bulk loading
-- (much faster than checking/maintaining them during the load).

-- foreign keys
ALTER TABLE ic_key_value ADD CONSTRAINT fk_ic_key_value_key_code FOREIGN KEY (key_code) REFERENCES ic_key (code);
ALTER TABLE ic_key_value ADD CONSTRAINT fk_ic_key_value_parent_id FOREIGN KEY (parent_id) REFERENCES ic_key_value (id);
ALTER TABLE ic_notation ADD CONSTRAINT fk_ic_notation_key_code FOREIGN KEY (key_code) REFERENCES ic_key (code);
ALTER TABLE ic_notation ADD CONSTRAINT fk_ic_notation_parent_id FOREIGN KEY (parent_id) REFERENCES ic_notation (id);
ALTER TABLE ic_notation_child ADD CONSTRAINT fk_ic_notation_child_parent_id FOREIGN KEY (parent_id) REFERENCES ic_notation (id);
ALTER TABLE ic_notation_child ADD CONSTRAINT fk_ic_notation_child_child_id FOREIGN KEY (child_id) REFERENCES ic_notation (id);
ALTER TABLE ic_notation_closure ADD CONSTRAINT fk_ic_notation_closure_ancestor_id FOREIGN KEY (ancestor_id) REFERENCES ic_notation (id);
ALTER TABLE ic_notation_closure ADD CONSTRAINT fk_ic_notation_closure_descendant_id FOREIGN KEY (descendant_id) REFERENCES ic_notation (id);
ALTER TABLE ic_notation_ref ADD CONSTRAINT fk_ic_notation_ref_notation_id FOREIGN KEY (notation_id) REFERENCES ic_notation (id);
ALTER TABLE ic_notation_ref ADD CONSTRAINT fk_ic_notation_ref_target_id FOREIGN KEY (target_id) REFERENCES ic_notation (id);
ALTER TABLE ic_notation_ref ADD CONSTRAINT fk_ic_notation_ref_target_key FOREIGN KEY (target_key) REFERENCES ic_key_value (id);
ALTER TABLE ic_notation_text ADD CONSTRAINT fk_ic_notation_text_notation_id FOREIGN KEY (notation_id) REFERENCES ic_notation (id);
ALTER TABLE ic_notation_text ADD CONSTRAINT fk_ic_notation_text_language FOREIGN KEY (language) REFERENCES ic_language (code);
ALTER TABLE ic_notation_keyword ADD CONSTRAINT fk_ic_notation_keyword_notation_id FOREIGN KEY (notation_id) REFERENCES ic_notation (id);
ALTER TABLE ic_notation_keyword ADD CONSTRAINT fk_ic_notation_keyword_language FOREIGN KEY (language) REFERENCES ic_language (code);
ALTER TABLE ic_key_value_text ADD CONSTRAINT fk_ic_key_value_text_key_value_id FOREIGN KEY (key_value_id) REFERENCES ic_key_value (id);
ALTER TABLE ic_key_value_text ADD CONSTRAINT fk_ic_key_value_text_language FOREIGN KEY (language) REFERENCES ic_language (code);
ALTER TABLE ic_key_value_keyword ADD CONSTRAINT fk_ic_key_value_keyword_key_value_id FOREIGN KEY (key_value_id) REFERENCES ic_key_value (id);
ALTER TABLE ic_key_value_keyword ADD CONSTRAINT fk_ic_key_value_keyword_language FOREIGN KEY (language) REFERENCES ic_language (code);
ALTER TABLE ic_keyword_ref ADD CONSTRAINT fk_ic_keyword_ref_language FOREIGN KEY (language) REFERENCES ic_language (code);
ALTER TABLE ic_notation_search ADD CONSTRAINT fk_ic_notation_search_notation_id FOREIGN KEY (notation_id) REFERENCES ic_notation (id);
ALTER TABLE ic_notation_search ADD CONSTRAINT fk_ic_notation_search_language FOREIGN KEY (language) REFERENCES ic_language (code);
ALTER TABLE ic_key_value_search ADD CONSTRAINT fk_ic_key_value_search_key_value_id FOREIGN KEY (key_value_id) REFERENCES ic_key_value (id);
ALTER TABLE ic_key_value_search ADD CONSTRAINT fk_ic_key_value_search_language FOREIGN KEY (language) REFERENCES ic_language (code);

-- secondary indexes

CREATE INDEX ix_notation_template ON ic_notation (template);
CREATE INDEX ix_notation_parent   ON ic_notation (parent_id);
CREATE INDEX ix_notation_key      ON ic_notation (key_code);
CREATE INDEX ix_notation_depth    ON ic_notation (depth, seq);

CREATE INDEX ix_child_child       ON ic_notation_child (child_id);
CREATE INDEX ix_closure_desc      ON ic_notation_closure (descendant_id);
CREATE INDEX ix_ref_target        ON ic_notation_ref (target_id);

CREATE INDEX ix_kv_parent         ON ic_key_value (parent_id);
CREATE INDEX ix_kv_key            ON ic_key_value (key_code, depth, ordinal);

-- trigram indexes for substring matching (LIKE '%term%'), composite with
-- language so that only the rows of the requested language are matched
CREATE INDEX ix_nsearch_terms ON ic_notation_search
  USING gin (language, terms gin_trgm_ops);
CREATE INDEX ix_ksearch_terms ON ic_key_value_search
  USING gin (language, terms gin_trgm_ops);

CREATE INDEX ix_kwref_source  ON ic_keyword_ref (language, source_norm);

ANALYZE;
