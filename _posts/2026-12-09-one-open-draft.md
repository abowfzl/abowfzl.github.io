---
title: "One open draft, except when two are allowed"
date: 2026-12-09 19:05:00 +0330
permalink: /writing/one-open-draft/
categories: [Engineering]
lab: drafts
tags: [Java, PostgreSQL, JDBC, Concurrency]
topic: "Java · PostgreSQL"
excerpt: "A customer arrives twice, once from an invitation and once directly. A single unique key rejects the wrong request. Try the rule before writing the index."
header:
  teaser: /assets/images/notes/drafts.jpg
---

A customer opens a loan application on their phone. Later they tap a link in an invitation. Should the app take them back to the draft on the phone?

I used to think the hard part of that question was the race between two requests. In this case the hard part came a little earlier: **what, exactly, would make them the same application?**

For the start-and-resume flow I worked on at Bajet, a referral changed the answer. In the example below, each invitation stands in for a referral. All the identifiers and states are fictional.

## Try to break the rule

One person, one product. There’s an open direct draft and an open draft from invitation A. Try starting another application below.

{% include draft-picker.html %}

The direct route is unique per person and product. Each invitation is unique in its own right. Closing a draft takes it out of the open set, but the history has to stay. Assume an invitation ID is globally unique, the server has already established who owns it, and it can be used again after closure. Change any of those assumptions and the keys deserve another look.

## Three tempting indexes

**Unique on person and product.** Now an invitation competes with the direct route. An applicant with a normal draft can’t open a valid invitation.

**Unique on person, product and invitation.** Under PostgreSQL’s default null semantics, two direct drafts with a null invitation can coexist. PostgreSQL 15 introduced `NULLS NOT DISTINCT`, which can help with that part. But this key still ties an invitation to the other two columns. It won’t enforce the global invitation rule on its own.

**Add status to the unique key.** Now one row can be in draft and another in review. Both count as open. And you’ve accidentally limited the number of historical rows that can share a terminal status.

{% include plate.html src="catalog.jpg" alt="A reader working at a library card catalogue in 1942." caption="Different questions call for different ways to find a record. Here, one lookup starts from a person and the other from an invitation." source="https://commons.wikimedia.org/wiki/File:1942_2854866922_card_catalog.jpg" credit="San José Public Library · CC BY-SA 2.0" %}

## Two small indexes

Use a partial unique index for each population. In the example `owner_id`, `kind` and `state` are required. The invitation is optional.

```sql
CREATE UNIQUE INDEX one_direct_draft
    ON drafts (owner_id, kind)
    WHERE invite_id IS NULL
      AND state IN ('draft', 'review');

CREATE UNIQUE INDEX one_invited_draft
    ON drafts (invite_id)
    WHERE invite_id IS NOT NULL
      AND state IN ('draft', 'review');
```

The predicates decide which rows participate. The columns in parentheses decide which of those rows collide. That separation is what lets us keep every closed application.

Before building the indexes on existing data, I’d run two grouped counts using exactly the same predicates and investigate any group with more than one row. Picking the newest row automatically could discard the draft the applicant actually signed.

{% include plate.html src="keys.svg" alt="Direct open drafts enter an index on owner and kind. Invited open drafts enter an index on invitation. Closed rows enter neither." caption="A row changing from closed to review has to qualify again. Updates can violate these indexes too." %}

## What does the second Java request see?

Run two transactions. Both try the same invitation. Keep the first transaction open and observe the second connection from PostgreSQL. There are two interesting finishes:

```text
A commits     → B receives SQLSTATE 23505
A rolls back  → B inserts the draft
```

The second connection waited in both runs. I wanted to be sure we really had contention, so the [Java experiment]({{ '/assets/examples/Drafts.java' | relative_url }}){: download="Drafts.java" } checks `pg_blocking_pids` before letting A finish. A fixed sleep could just as easily have tested two sequential inserts on a slow machine.

In a Spring service, a constraint violation may surface at flush or commit rather than on the line that calls `save`. I’d let the failed transaction roll back and handle the expected conflict outside that boundary. In a new transaction, look up the open draft by the same rule and check access before returning it.

Don’t translate every 23505 into “resume.” Check the violated index name as well as the SQL state. A conflict on an unrelated identifier is a different bug. And the winner may have closed its draft between the conflict and the read. That case needs a fresh decision, not an empty success response.

## The next change I’d worry about

Imagine a new state called `awaiting_documents`. Product considers it open. Neither index does. Move the current draft into that state and the next request can create another one.

That’s the regression test I’d put alongside the migration. Walk every supported state through both routes, including updates from one open state to another. If the set changes, ship the database rule and the resume query together.

[Run the two-connection test]({{ '/workbench/' | relative_url }}#java) with Java 21, pgJDBC and a disposable PostgreSQL database. The test creates a uniquely named table and drops it on normal exit. See also [PostgreSQL’s partial indexes](https://www.postgresql.org/docs/current/indexes-partial.html) and [how uniqueness checks wait](https://www.postgresql.org/docs/current/index-unique-checks.html).
