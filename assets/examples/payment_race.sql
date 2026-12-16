-- PostgreSQL, Read Committed. Use a disposable database.
-- Run each section manually, not the entire file at once.
-- To repeat with ROLLBACK instead of COMMIT, use a fresh database.
-- A verified top-up cannot be edited in this exercise.

-- 1. Session A: set up the tables with autocommit on.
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

-- 2. Session A: leave this transaction open.
BEGIN;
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

-- 3. Session B: run the same statement with autocommit on. It should wait.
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

-- 4. Session A: choose COMMIT or ROLLBACK (not both).
COMMIT;
-- ROLLBACK;

-- 5. After B returns, run in either session. Expect 2500 | 1 | 2500.
SELECT w.balance_cents, count(c.top_up_id) AS credits,
       coalesce(sum(c.amount_cents), 0) AS credited_cents
FROM wallets AS w
LEFT JOIN wallet_credits AS c
  ON c.wallet_id = w.id AND c.top_up_id = 42
WHERE w.id = 7
GROUP BY w.id, w.balance_cents;
