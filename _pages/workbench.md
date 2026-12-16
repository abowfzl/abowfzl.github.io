---
layout: single
classes: field-notes
title: "Workbench"
permalink: /workbench/
breadcrumbs: false
author_profile: true
description: "Ten small code experiments in Java, C#, PostgreSQL and Python. Try five of them in the browser or download the whole set."
---

Most of the bugs I write about are easier to explain with two requests, a handful of rows and a way to stop the clock. Here are the small experiments behind the articles. All the data is fictional.

{% include bench-menu.html %}

## Run them locally

[Download all ten examples (ZIP)]({{ '/assets/examples/workbench.zip' | relative_url }}){: .cv-link download="workbench.zip" }

Unpack the archive first. It includes a README, one Maven project and four independent .NET console projects. Use a disposable database for the PostgreSQL examples.

### Java 21
{: #java }

From the `java` directory, use Maven 3.9 or later:

```sh
mvn compile dependency:copy-dependencies
java -cp "target/classes:target/dependency/*" AdviceOrder
```

On Windows use `target/classes;target/dependency/*` instead. Or open the Maven project in your IDE and run the main class.

- [AdviceOrder]({% post_url 2026-08-06-inherited-handler %}) builds two Spring MVC dispatchers in memory. Look for `inherited` and `required` next to the same status code.
- [Drafts]({% post_url 2026-12-09-one-open-draft %}) uses two real connections. Set `DEMO_JDBC`, `DEMO_USER` and `DEMO_PASSWORD` in your local environment for a disposable PostgreSQL database, then replace `AdviceOrder` with `Drafts` in the command. The user needs permission to create and drop a table.

### C# and .NET 9
{: #dotnet }

From the archive root, run `dotnet run --project dotnet/TwoEditors`. Change the project name to try another case.

- [TwoEditors]({% post_url 2025-08-13-two-editors %}) compares a blind save with an atomic revision check.
- [NoResponse]({% post_url 2026-02-26-no-response %}) forces eight HTTP client outcomes without a network connection.
- [RecoveryDesk]({% post_url 2026-10-04-hangfire-recovery %}) races two recovery scans in memory. No Hangfire server required.
- [ChunkBoundaries]({% post_url 2025-04-29-where-a-line-belongs %}) checks every possible split of nine UTF-8 inputs.

### Python 3.10+
{: #python }

No packages to install. In the `python` folder:

- [python patch_review.py]({% post_url 2025-11-18-when-a-patch-passes %}) compares three possible repairs against six examples.
- [python settlement_demo.py]({% post_url 2026-05-21-replaying-a-day-in-airflow %}) runs the reconciliation logic on three pairs of snapshots. The Airflow DAG is in the article.

### PostgreSQL 14+
{: #postgres }

- [WriterWindow.sql]({% post_url 2026-10-29-old-writer %}) runs a rolling migration rehearsal on temporary tables in one connection.
- [payment_race.sql]({% post_url 2026-12-15-payment-callback-race %}) is a two-terminal walkthrough. **Don’t run the whole file at once.** Follow the section comments and repeat with a fresh database for the rollback case.
