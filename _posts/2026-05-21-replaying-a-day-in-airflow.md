---
title: "When a cron job becomes an Airflow workflow"
date: 2026-05-21 09:00:00 +0330
permalink: /writing/replaying-a-day-in-airflow/
categories: [Engineering]
tags: [Apache Airflow, Python, Workflows, Reconciliation]
excerpt: "A settlement file arrives two days late. Which parts of Tuesday’s report should run again, and which inputs should they use?"
classes: field-notes
breadcrumbs: false
header:
  teaser: /assets/images/notes/workflow.jpg
topic: "Apache Airflow"
lab: replay
---

It’s Thursday morning. Someone sends you a corrected settlement file for Tuesday and asks, “Can you run Tuesday again?”

I like this question because a perfectly good daily job can have a terrible answer.

Say the job runs at 6 a.m. It reads yesterday’s payments, downloads a file from a provider, compares the two and emails a spreadsheet. You can put all four steps in one script and run it from cron. For a while, that’s what I’d do.

Now run that script on Thursday. *Yesterday* is Wednesday. Fix the date and you still have a second problem: Tuesday’s payments may have changed since the first report went out. If the total moves, was it the corrected file or a change in your own records?

## What does “again” mean?

I’d ask the person who requested the report to choose between two numbers:

- **What would we have reported on Wednesday morning if we’d had the right file?** Keep the original internal snapshot. Replace only the provider file.
- **What do we know about Tuesday now?** Take a new internal snapshot as well. Include any corrections posted since Wednesday.

Both are reasonable. They tell different stories. For this example I’ll take the first one.

Here’s a tiny ledger, in cents. The provider left out one payment in the original file. Our system also recorded a late correction to a different payment on Thursday.

| Payment | Original ledger | Original file | Corrected file | Latest ledger |
|:--------|----------------:|--------------:|---------------:|--------------:|
| A | 1,200 | 1,200 | 1,200 | 1,200 |
| B | 800 | missing | 800 | 800 |
| C | 500 | 500 | 500 | 400 |
| Total | 2,500 | 1,700 | 2,500 | 2,400 |

With the original ledger, the corrected file closes the 800-cent gap. With the latest ledger, we open a new 100-cent gap. If we overwrite the original report with the new one, a reviewer may spend the afternoon looking for a problem in the wrong file.

{% include replay.html %}

## Give the run a receipt

Before I split the job into tasks, I want a small record that identifies exactly what went into a report. Here’s one possible manifest for the correction:

```json
{
  "business_date": "2026-05-12",
  "currency": "USD",
  "ledger_snapshot": "ledger/2026-05-12/v1",
  "provider_file": "settlement/2026-05-12/v2",
  "matching_rules": "v3"
}
```

Those paths have to point to immutable objects. A path called `v1` that someone can overwrite is just a promise. I’d keep the storage version IDs or verify each file against a recorded checksum. I’d also keep the code revision that implements the matching rules.

You can [download the example as a Python file]({{ '/assets/examples/settlement_demo.py' | relative_url }}){: download="settlement_demo.py" } and run `python settlement_demo.py` with Python 3.10 or later. No Airflow installation is needed for this part. The three reports print the ledger minus the provider total: `800`, `0` and `-100` cents. The example also compares each payment ID, since two errors can cancel each other out in the total.

The business date comes from the settlement agreement. If the provider closes its day at midnight in a particular time zone, use that boundary. The time a worker happened to start is irrelevant.

## Where I’d bring in Airflow

At Exbito I moved cron jobs into .NET background services. I’d still reach for a hosted service or Hangfire for a small job that lives inside a .NET application. What would change my mind here is the need to rerun **one branch** of the work and inspect its history independently.

In Airflow, a workflow is a directed acyclic graph (DAG). Each task can wait for other tasks, but the dependencies can’t form a loop. For this report, I’d read the manifest once and let the two input checks run independently. Matching needs both to succeed. Publishing needs a completed comparison.

![A ledger check and a settlement file check both feed the comparison, which produces a report.]({{ '/assets/images/settlement-workflow.svg' | relative_url }})

Here’s the dependency wiring in Airflow 3. Put the example module on the workers’ Python path. This DAG takes a manifest ID (`original`, `corrected` or `restated`) when you trigger it manually. It prints the result to the task log rather than publishing anything.

```python
from airflow.sdk import Param, dag, get_current_context, task
import pendulum


@dag(
    schedule=None,
    start_date=pendulum.datetime(2026, 1, 1, tz="UTC"),
    catchup=False,
    params={
        "manifest_id": Param(
            "original", enum=["original", "corrected", "restated"]
        )
    },
)
def settlement_correction():
    @task
    def load_manifest():
        from settlement_demo import read_manifest
        params = get_current_context()["params"]
        return read_manifest(params["manifest_id"])

    @task(retries=2)
    def check_source(manifest, source):
        from settlement_demo import validate_snapshot
        return validate_snapshot(manifest, source)

    @task
    def compare(manifest, ledger, settlement):
        from settlement_demo import reconcile
        return reconcile(manifest, ledger, settlement)

    @task
    def preview_report(result):
        from settlement_demo import show_revision
        show_revision(result)

    manifest = load_manifest()
    ledger = check_source.override(task_id="check_ledger")(
        manifest, "ledger_snapshot"
    )
    settlement = check_source.override(task_id="check_file")(
        manifest, "provider_file"
    )
    preview_report(compare(manifest, ledger, settlement))


settlement_correction()
```

The Python calls at the bottom describe dependencies. They don’t download anything while Airflow parses the file. At execution time, the tasks pass small references through [XCom](https://airflow.apache.org/docs/apache-airflow/stable/core-concepts/xcoms.html). In this example each worker has the same fixtures. In production I’d keep the rows in shared storage. A local file on one worker may not exist on the worker that runs the comparison.

For the scheduled version, I’d have a separate step create the manifest from an explicit [data interval](https://airflow.apache.org/docs/apache-airflow/stable/core-concepts/dag-run.html#data-interval) and the agreed cutoff. A backfill can generate runs for past intervals. It can’t recreate a snapshot you never kept.

## Reading the graph

{% include plate.html src="airgraph.png" alt="Airflow’s Graph view shows parallel branches converging at empty_1 and fanning out into three tasks." caption="Graph view in the Airflow documentation. This is the project’s example DAG, not the settlement exercise." source="https://airflow.apache.org/docs/apache-airflow/stable/ui.html" credit="Apache Software Foundation · Apache 2.0" %}

Follow the arrows into `empty_1` in the upper half of the screenshot. In our smaller graph, `compare` plays the same role: it waits for two checks. If a read times out, I’d look at that check’s log first. Clearing a healthy sibling would only make it harder to see what happened.

For a **different file**, I’d start a new run with a different manifest. Clearing a task is useful when the input is still right and a worker simply needs another try.

## A green run can contain a mismatch

A failed comparison and a completed comparison that found a problem need different responses. Here’s what I’d put in the runbook:

| Situation | What I want the workflow to do |
|:----------|:--------------------------------|
| Storage times out | Retry the read against the pinned version. |
| A file contains the same payment ID twice | Stop before matching. Report the duplicate key. |
| Both inputs are valid but amounts differ | Finish the comparison and publish the discrepancy. |
| The report was saved but the worker died before acknowledging it | Find the same revision on retry. Do not publish a second copy. |

The short DAG above retries any exception raised by `check_source`, even a duplicate ID. In a deployed version I’d catch permanent validation errors and raise [AirflowFailException](https://airflow.apache.org/docs/apache-airflow/stable/core-concepts/tasks.html#special-exceptions) so the worker skips the remaining retries. A transient storage error can still use them.

In this example I’ve assumed one row per payment per source. A provider that splits fees or partial settlements across rows needs a different matching key. I’d settle that question before writing the join.

For publication, I’d enforce one report per manifest ID in the database, assuming a manifest ID always names the same inputs and rules. A correction gets a new ID and a link to the report it supersedes. I’d keep email delivery separate so a failed attachment doesn’t force a fresh comparison.

## The test I’d run first

Give the workflow the original ledger and the corrected provider file. Expect zero missing payments and zero amount mismatches. Then change the *latest* ledger, clear the comparison task and run it again with the same manifest. The total discrepancy should still be zero cents, with no missing or mismatched payments. If the 100-cent gap appears, something is reading live data.

That’s the test I want to pass before worrying about executors, worker counts or schedules. And I’d keep the actual decision to confirm a payment out of this DAG. That decision has its own timing problem: [what if a callback and a recovery worker both get there first?]({% post_url 2026-12-15-payment-callback-race %})
