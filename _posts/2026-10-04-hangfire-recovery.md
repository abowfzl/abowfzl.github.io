---
title: "Would you requeue this job?"
date: 2026-10-04 16:25:00 +0330
permalink: /writing/hangfire-recovery/
categories: [Engineering]
lab: jobs
tags: [CSharp, Hangfire, Reliability]
topic: "C# · Hangfire"
excerpt: "Four tickets are stuck at “In progress.” One is waiting its turn, one has already succeeded, and two recovery workers are about to race."
header:
  teaser: /assets/images/notes/jobs.jpg
---

It’s 09:10. A credit check has said **In progress** for an hour. You open the job dashboard and find a retry scheduled for 09:12.

Would you press Requeue?

I wouldn’t. A scheduled retry already has a plan. The customer-facing status tells us very little about what the worker is doing.

At Bajet I worked on a Hangfire recovery job for credit checks that hadn’t finished. We kept a job reference with the request and checked for active work before enqueueing a replacement. Here are four fictional tickets to show where I’d take that idea next. Assume the grace period has passed and the operation is a read-only inquiry.

{% include job-desk.html %}

## The state I’m most suspicious of is “Succeeded”

A job can complete its method successfully without producing the result a customer is waiting for. It might have started a longer process, handed work to another queue or returned early because it couldn’t find the expected record.

I’d first line up three things: the request’s last transition, the job reference that was current at that time, and the result recorded for the inquiry. A result already in storage is a reason to repair the projection the user sees, not to ask the provider the same question again.

A missing job tells a different story. Hangfire can expire records in final states. By the time a recovery scan runs, the dashboard may have forgotten work that really happened. And if the storage query itself timed out, you don’t even know whether the record is missing.

{% include plate.html src="recovery.svg" alt="An in-progress request points to job 8. Two scans read it. Only one conditional claim can advance the generation to 9 and write intent 9." caption="One place to arbitrate between scans: the durable request row, before either scanner calls the queue." %}

## Two careful workers can still make a mess

Imagine we’ve decided a read is safe to repeat and the stored job is terminal. Two copies of the scan run together:

```text
09:10:01.100   North reads attempt 8   → failed
09:10:01.109   South reads attempt 8   → failed
09:10:01.113   North enqueues a replacement
09:10:01.118   South enqueues a replacement
```

Both checked the right job. The check didn’t reserve the right to replace it.

In a design with multiple scanners, I’d put the reservation in the application database. Here’s a PostgreSQL sketch. The second table stores a request to enqueue work and has a unique key on `(ticket_id, generation)`.

```sql
WITH won AS (
    UPDATE tickets
       SET generation = generation + 1,
           state = 'dispatch_pending'
     WHERE id = :id
       AND generation = :observed
       AND state = 'in_progress'
       AND recover_after <= CURRENT_TIMESTAMP
    RETURNING id, generation
)
INSERT INTO dispatch_intents (ticket_id, generation)
SELECT id, generation FROM won;
```

The parameters are bound by the caller. A scanner that updates nothing has no intent to insert. If the insert fails, neither change commits. This is a proposed extension to the example, not a description of the production schema.

## Pull the plug in three places

**After committing the intent, before enqueueing.** A dispatcher can still find the pending intent. That’s why I wouldn’t write a permanent “requeued” flag before making the call.

**After enqueueing, before saving the new job ID.** The dispatcher may enqueue twice. Give each job the same ticket and generation. Claim pending work atomically at the worker boundary, use a recoverable lease for abandoned claims, and make any external effects independently safe to repeat. A database outbox alone can’t promise a single delivery.

**After the original worker wakes up.** A late completion from attempt 8 shouldn’t overwrite the result of attempt 9. Include the generation and current state in the completion predicate. If the older answer is still valuable, retain it as evidence for reconciliation.

A generation check protects local writes. It can’t unsend a request. For an operation that incurs a fee, I’d need an authoritative lookup or an idempotency contract before trying again.

## Try it with two scanners

[RecoveryDesk.cs]({{ '/assets/examples/RecoveryDesk.cs' | relative_url }}){: download="RecoveryDesk.cs" } is a .NET 9 console exercise. It checks nine queue-state decisions, starts two scans that saw the same generation, then attempts a late completion. It uses a lock and memory to model a single atomic claim; it doesn’t run Hangfire or test process crashes.

For a real installation, check how [Hangfire transitions between states](https://docs.hangfire.io/en/latest/background-methods/index.html) and what [automatic retries](https://docs.hangfire.io/en/latest/background-processing/dealing-with-exceptions.html) are already configured. My first question when a job looks stuck is still: *Is someone already coming back for it?*
