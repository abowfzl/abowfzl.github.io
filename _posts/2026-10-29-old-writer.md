---
title: "Leave the old writer running"
date: 2026-10-29 11:10:00 +0330
permalink: /writing/old-writer/
categories: [Engineering]
tags: [Java, PostgreSQL, Liquibase, Migrations]
topic: "Java · Migrations"
excerpt: "A rehearsal for a rolling release. The migration works on yesterday’s rows. The dangerous row is the one written a moment later."
header:
  teaser: /assets/images/notes/bridge.jpg
---

My favorite test for a new database column is to run the old application against it.

That sounds backwards until you think about a rolling release. The first binary to see the new schema may be the one you compiled last month. And if the rollout goes badly, that binary may be the one you need to bring back.

I ran into this compatibility problem while working on a session metadata migration for a Java service at Bajet. For the rehearsal below I’ve replaced the session with a notebook entry. The new column tells us where the entry came from.

{% include plate.html src="bridge-build.jpg" alt="The Golden Gate Bridge during construction, with the towers in place and the road deck still unfinished." caption="The Golden Gate Bridge during construction. The interim state rarely makes it into the final drawing." source="https://commons.wikimedia.org/wiki/File:The_Golden_Gate_Bridge_under_construction.jpg" credit="U.S. National Park Service · Public domain" %}

## Rehearsal one: the quiet database

The old program writes `INSERT INTO entries (id) VALUES (?)`. The new program will include `origin` for every entry. The service wants the column to be non-null.

This plan looks reasonable on a copy of yesterday’s data:

```sql
ALTER TABLE entries ADD COLUMN origin text;
UPDATE entries SET origin = 'legacy' WHERE origin IS NULL;
ALTER TABLE entries ALTER COLUMN origin SET NOT NULL;
```

It even passes the migration test on an empty database. Now put an old writer between the second and third steps.

## Rehearsal two: one extra row

```diff
 UPDATE entries SET origin = 'legacy' WHERE origin IS NULL;
+INSERT INTO entries (id) VALUES (2);
 ALTER TABLE entries ALTER COLUMN origin SET NOT NULL;
```

PostgreSQL refuses the last statement. The new row missed the backfill.

There’s an important objection here: if all three statements execute in **one transaction** while the table lock is held, another session can’t sneak an insert into that gap. Correct. It waits instead. Once the migration commits, the old insert can fail because it omits a required column that has no default.

In the first case the migration goes red. In the second the migration looks fine and the application starts failing writes.

{% include plate.html src="rollout.svg" alt="The old writer and new writer both need to work while the database supplies a default. Only after retiring the old writer can we remove the default." caption="The compatibility window includes the time during which rolling back the application is still an option." %}

## The decision that belongs outside the changelog

What should a reader make of an entry whose origin we don’t know?

If an old import and a web form look identical, a default of `web` will quietly invent a large audience for the web app. Every dashboard using that field will inherit the guess. I’d rather let the product distinguish *unknown* from *web*. That’s a real value with a defined meaning.

If downstream behavior needs an exact origin, I can’t solve the problem by inventing a better string. I’d keep the field optional while upgrading writers and collecting reliable history, then decide what to do with the remaining rows.

For the notebook, “unknown” is acceptable. Here’s the release plan I’d sign off on.

### Before the deployment

Add the column with a constant default:

```sql
ALTER TABLE entries
    ADD COLUMN origin text NOT NULL DEFAULT 'unknown';
```

On PostgreSQL 11 and later, adding a column with a nonvolatile constant default generally avoids rewriting the whole table. It still needs a table lock. A long-running transaction can leave the migration waiting and other requests piling up behind it. I’d agree on a short lock budget with operations and retry the change later rather than let it wait indefinitely.

### While both versions are live

Exercise the actual old insert. Then exercise the SQL emitted by the new JPA mapping, including the case where the Java property is unset.

```sql
INSERT INTO entries (id) VALUES (2);                 -- unknown
INSERT INTO entries (id, origin) VALUES (3, 'web');  -- web
INSERT INTO entries (id, origin) VALUES (4, NULL);   -- 23502
```

A database default applies to a missing column or an explicit `DEFAULT`. Sending `NULL` is a different instruction. A migration test running only handwritten SQL might miss that the new ORM mapping includes the column and binds a null.

For a Hibernate service, I’d put the compatibility case in a database integration test. Start with the new Liquibase changelog already applied. Use raw SQL for the old statement, then read the result through the new entity mapping. A sketch using Spring’s `JdbcTemplate` and JPA:

```java
jdbc.update("insert into entries (id) values (?)", 2L);
entityManager.clear();
var oldRow = entityManager.find(Entry.class, 2L);
assertEquals("unknown", oldRow.getOrigin());
```

The other direction needs a real flush. Persist an entry built by the new code, call `flush()`, clear the persistence context and read it again. Without that round trip the assertion can just be checking the Java object you populated a line earlier. I’d also open the row with the old reader if the service uses positional projections or `SELECT *`.

If we later recover the real source from import records, update only rows that still say `unknown`. Otherwise a slow backfill can overwrite a more accurate value written in the meantime.

### After the last old writer

Count the scheduled tasks and bulk importers too. If the default is only a compatibility measure, drop it when all writers supply a value **and** the rollback window has closed. From there on, an omitted value becomes a visible error. If “unknown” is a normal long-term input, keeping the default may be the better contract.

---

[Download the PostgreSQL rehearsal]({{ '/assets/examples/WriterWindow.sql' | relative_url }}){: download="WriterWindow.sql" }. Run it in one connection with `psql -v ON_ERROR_STOP=1 -f WriterWindow.sql` against a scratch database. It uses temporary tables, simulates the sequence of writes and rolls everything back. It checks three expected failures and leaves the three successful origins as `import`, `unknown` and `web` before rollback. It doesn’t measure lock time on a production-sized table.

PostgreSQL documents the [fast default behavior](https://www.postgresql.org/docs/current/ddl-alter.html) and the [locks taken by ALTER TABLE](https://www.postgresql.org/docs/current/sql-altertable.html). The release question I’d leave on the ticket is shorter: *Can yesterday’s build still save an entry?*
