---
title: "The bank replied twice. Who credits the wallet?"
date: 2026-12-15 09:15:00 +0330
permalink: /writing/payment-callback-race/
categories: [Engineering]
tags: [Payments, PostgreSQL, Concurrency, Idempotency]
excerpt: "A late callback and a recovery worker both see a successful payment. A small PostgreSQL example shows why checking the status first is not enough."
classes: field-notes
breadcrumbs: false
header:
  teaser: /assets/images/notes/credit.jpg
topic: "PostgreSQL · Payments"
---

A customer tops up a wallet with $25. The bank takes the money. The browser sits on a spinner, then gives up.

A minute later, a background worker asks the provider what happened. It gets a positive answer. Just then, the delayed callback arrives with news of the same payment.

I’ve worked on both sides of this problem: handling callbacks and recovering payments left in an uncertain state. The tricky case is when **both paths are right**. The payment really did succeed. The wallet should still go up by only $25.

I’ll use a fictional wallet and a small PostgreSQL example here. The names, amounts and timing are made up.

{% include plate.html src="card-reader.jpg" alt="A bank card in a payment terminal." caption="The familiar version of the same question: the terminal took too long to respond. Would you insert the card again?" source="https://commons.wikimedia.org/wiki/File:Card_Payment_(176811287).jpeg" credit="Mañico · CC0" %}

## The test that passes too easily

A typical test calls the handler twice. After the first call, the payment is marked complete. The second call sees that status and returns. The test passes.

Now pause the first handler just after it reads the status.

| Step | Callback handler | Recovery worker |
|:----:|:-----------------|:----------------|
| 1 | Reads `pending` | |
| 2 | | Reads `pending` |
| 3 | Adds $25 | |
| 4 | | Adds $25 |
| 5 | Marks payment complete | Marks payment complete |

The payment row looks fine. The balance is wrong. A dashboard that counts completed payments will show exactly one.

This is why I prefer an assertion about **money**: for payment 42, there must be exactly one credit of 2,500 cents to the intended wallet. I’d check the ledger and the change in balance, not just the final payment status.

## Decide what counts as the same thing

A callback ID identifies a delivery. A recovery job has a different ID. Neither tells us which wallet credit we’re talking about.

For a simple top-up I’d assign an internal payment ID before the customer leaves for the bank. Both handlers must independently verify the provider’s outcome and resolve it to that same payment. I’d check the merchant, provider reference, amount and currency against the stored request. The wallet ID comes from our own record.

![The callback and the recovery job both point to payment 42. The wallet receives a single $25 credit.]({{ '/assets/images/payment-race.svg' | relative_url }})

This example assumes one successful capture per payment, a single currency and no partial credits. If one order can have two captures, the order ID is too broad. Use the capture or another key that identifies the individual financial event. A refund needs its own entry, too.

## Give the credit a unique home

For a wallet held in the same PostgreSQL database as the payment, I’d make the credit itself the durable record of whether the money moved. Here’s a minimal schema you can try in a scratch database.

```sql
CREATE TABLE wallets (
    id bigint PRIMARY KEY,
    balance_cents bigint NOT NULL DEFAULT 0
);

CREATE TABLE top_ups (
    id bigint PRIMARY KEY,
    wallet_id bigint NOT NULL REFERENCES wallets(id),
    amount_cents bigint NOT NULL CHECK (amount_cents > 0),
    verified_at timestamptz
);

CREATE TABLE wallet_credits (
    top_up_id bigint PRIMARY KEY REFERENCES top_ups(id),
    wallet_id bigint NOT NULL REFERENCES wallets(id),
    amount_cents bigint NOT NULL CHECK (amount_cents > 0)
);

INSERT INTO wallets (id) VALUES (7);
INSERT INTO top_ups VALUES (42, 7, 2500, now());
```

The example starts **after verification**. The top-up is immutable from this point on. Neither the browser nor the callback supplies an amount to the following statement.

```sql
WITH new_credit AS (
    INSERT INTO wallet_credits (top_up_id, wallet_id, amount_cents)
    SELECT id, wallet_id, amount_cents
    FROM top_ups
    WHERE id = 42 AND verified_at IS NOT NULL
    ON CONFLICT (top_up_id) DO NOTHING
    RETURNING wallet_id, amount_cents
)
UPDATE wallets AS w
SET balance_cents = w.balance_cents + c.amount_cents
FROM new_credit AS c
WHERE w.id = c.wallet_id
RETURNING w.id, w.balance_cents;
```

The important part is where the update gets its input. Only the handler that inserted a credit has a row in `new_credit`. If the insert loses the race, the update has nothing to add. If the update errors, the whole statement rolls back, including the credit.

There’s no second “credited” flag to keep in sync here. The credit row is the evidence. In a system that also maintains a payment state or writes an outbox event, those local writes need to commit with the credit.

## Try it in two terminals

[Download the SQL walkthrough]({{ '/assets/examples/payment_race.sql' | relative_url }}){: download="payment_race.sql" } or copy the statements above. Create the tables and sample rows once in a scratch database, then open two sessions against that database. Use PostgreSQL’s default Read Committed isolation level.

1. In session A, run `BEGIN;` and execute the statement above. Leave the transaction open. You’ll see a balance of 2,500.
2. In session B, execute the same statement in autocommit mode. It should wait while A holds the uncommitted credit.
3. In A, run `COMMIT;`. B should now return **zero rows**.
4. In either session, inspect both the wallet and the ledger.

```sql
SELECT w.balance_cents, count(c.top_up_id) AS credits,
       coalesce(sum(c.amount_cents), 0) AS credited_cents
FROM wallets AS w
LEFT JOIN wallet_credits AS c
  ON c.wallet_id = w.id AND c.top_up_id = 42
WHERE w.id = 7
GROUP BY w.id, w.balance_cents;
```

For this empty starting wallet, expect `2500 | 1 | 2500`. Now repeat with a fresh fixture, but issue `ROLLBACK;` in A. This time B should insert the credit. You should end up with exactly the same numbers.

One subtlety: zero rows from the update does **not** prove the payment was already credited. The top-up might be missing or unverified. Read the stored state in a subsequent statement and distinguish those cases before reporting success. PostgreSQL explains the visibility details in its notes on [Read Committed](https://www.postgresql.org/docs/current/transaction-iso.html#XACT-READ-COMMITTED) and [ON CONFLICT](https://www.postgresql.org/docs/current/sql-insert.html#SQL-ON-CONFLICT).

<details class="margin-note" markdown="1">
<summary>Compare your terminal output with mine</summary>

```text
Session A    Session B          Balance    Credits
COMMIT       No row returned       2500          1
ROLLBACK     Insert succeeded      2500          1
```

I ran each case against a fresh wallet. The final rows look the same, but the winning session changes.
</details>

## What if the wallet is another service?

Then the SQL above protects the wrong boundary. A local transaction cannot roll back an HTTP request that already succeeded elsewhere.

Imagine the wallet accepted the credit and our worker crashed before saving the reply. A local flag written **before** the call risks losing the credit if the worker dies too soon. A flag written **after** it risks a second credit on retry.

I’d persist the intent to credit the wallet in a local outbox and send a stable operation key, such as `top-up:42:credit`, on every attempt. The wallet must enforce that key together with the balance change, reject conflicting payloads and retain the result for at least as long as we might retry. An outbox on its own can deliver a message twice.

If the remote service offers neither safe retries nor an authoritative way to look up that operation, I’d leave the payment unresolved and send it for reconciliation. A timeout tells me when I stopped waiting. It says nothing about when the other system stopped working.

The next morning, I’d ask a different question: do our entries agree with the provider’s settlement file? That’s the job I’d put in [a replayable reconciliation workflow]({% post_url 2026-05-21-replaying-a-day-in-airflow %}).
