-- PostgreSQL 14+. Entire example uses temporary tables in one connection.
-- Run as a script. No permanent tables, data or schema changes.
BEGIN;
CREATE TEMP TABLE notebook_before (id int PRIMARY KEY) ON COMMIT DROP;
INSERT INTO notebook_before VALUES (1);
ALTER TABLE notebook_before ADD COLUMN origin text;
UPDATE notebook_before SET origin = 'legacy' WHERE origin IS NULL;
-- An old binary writes AFTER the backfill.
INSERT INTO notebook_before(id) VALUES (2);
DO $$
BEGIN
    ALTER TABLE notebook_before ALTER COLUMN origin SET NOT NULL;
    RAISE EXCEPTION 'expected the constraint to fail';
EXCEPTION WHEN not_null_violation THEN
    RAISE NOTICE 'old writer left a null: %', SQLSTATE;
END $$;

CREATE TEMP TABLE notebook_after (id int PRIMARY KEY) ON COMMIT DROP;
INSERT INTO notebook_after VALUES (1);
ALTER TABLE notebook_after
    ADD COLUMN origin text NOT NULL DEFAULT 'unknown';
INSERT INTO notebook_after(id) VALUES (2);
INSERT INTO notebook_after(id, origin) VALUES (3, 'web');
-- An explicit NULL is not the same as omitting the column.
DO $$
BEGIN
    INSERT INTO notebook_after(id, origin) VALUES (4, NULL);
    RAISE EXCEPTION 'explicit NULL must fail';
EXCEPTION WHEN not_null_violation THEN
    RAISE NOTICE 'explicit null refused: %', SQLSTATE;
END $$;

-- A delayed enrichment must not replace a more precise value.
UPDATE notebook_after SET origin = 'import' WHERE id IN (1, 3) AND origin = 'unknown';
SELECT id, origin FROM notebook_after ORDER BY id;
DO $$
BEGIN
    IF (SELECT array_agg(origin ORDER BY id) FROM notebook_after)
        IS DISTINCT FROM ARRAY['import', 'unknown', 'web'] THEN
        RAISE EXCEPTION 'unexpected origin values';
    END IF;
END $$;

-- Contract only once every writer includes the column.
ALTER TABLE notebook_after ALTER COLUMN origin DROP DEFAULT;
DO $$
BEGIN
    INSERT INTO notebook_after(id) VALUES (5);
    RAISE EXCEPTION 'unexpected success after contract';
EXCEPTION WHEN not_null_violation THEN
    RAISE NOTICE 'old writer now fails: %', SQLSTATE;
END $$;
ROLLBACK;
