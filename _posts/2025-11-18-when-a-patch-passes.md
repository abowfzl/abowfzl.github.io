---
title: "The exception is gone. Is the fix any good?"
date: 2025-11-18 17:20:00 +0330
permalink: /writing/when-a-patch-passes/
categories: [Research]
tags: [Python, Testing, LLMs, ErrorLens]
topic: "Python · Software repair"
excerpt: "Three patches stop a daily report from crashing. Only one keeps a quiet day from looking like a day of free orders."
header:
  teaser: /assets/images/notes/repair.jpg
---

On Monday, three customers used vouchers and paid nothing. On Tuesday, nobody placed an order. What should the dashboard show for the average order value on each day?

I’d show **$0.00** on Monday and a dash on Tuesday. Whoever reads that report needs to know whether the store gave away three orders or didn’t sell anything.

Now give a coding assistant this function and its traceback:

```python
def average_cents(total, count):
    return total / count

# ZeroDivisionError: division by zero
```

A tempting patch is `return total / count if count else 0`. It runs. Monday and Tuesday now look identical.

## What my validator actually checked

I built [ErrorLens](https://github.com/abowfzl/ErrorLens) to explore how a language model might use earlier failures to suggest repairs. The system collects context around an error, looks for similar cases and passes that information to a patch generator.

When I look at the [validator in the public prototype](https://github.com/abowfzl/ErrorLens/blob/107ac1564bd2a0b0e9fc719d728de7c6785f3b70/src/agents/code_validator.py), one detail stands out. After Python’s `ast.parse` accepts a candidate, the code sets `validation_passed` to true. The block that would run generated tests is commented out in that version.

I’d rename that flag `syntax_ok`. That small change would make the next review a lot more honest.

{% include plate.html src="errorlens-plan.png" alt="Original ErrorLens design connecting context extraction, similar-case retrieval, patch generation, validation and rollback." caption="My original design sketch. The validator and execution environment are separate boxes for a reason. The diagram describes the design, not an evaluation result." source="https://github.com/abowfzl/ErrorLens/blob/107ac1564bd2a0b0e9fc719d728de7c6785f3b70/docs/system_architecture.png" credit="Original diagram" %}

The shop example is a small exercise I wrote for this article. It’s a way to ask what a stronger check would have to prove, without running a model or relying on a particular prompt.

## Agree on a contract before reading the patch

For this report, totals are nonnegative integer cents, counts are integers and refunds are handled elsewhere. I want the following behavior:

- A day with orders has an average, even if all the orders were free.
- An empty day has no average. The calculation returns `None`; the UI decides how to display it.
- A nonzero total with zero orders, or a negative count, means the input is inconsistent. Reject the batch.
- Keep the average exact until the presentation layer chooses a rounding rule.

That third case is the one I’d ask a teammate to keep out of the prompt. A common repair handles an empty day by returning `None` whenever the count is zero. It quietly accepts 900 cents of revenue with no orders.

## Six cases, three candidates

Here are three hand-written candidates. The last one is a reference implementation for the contract above.

```python
from fractions import Fraction


def silence(total, count):
    return total / count if count else 0


def missing_only(total, count):
    return total / count if count else None


def enforce_contract(total, count):
    if count < 0 or (count == 0 and total != 0):
        raise ValueError("Inconsistent batch")
    return Fraction(total, count) if count else None
```

{% include plate.html src="patch-matrix.svg" alt="Returning zero passes two of six cases, returning None passes three, and checking the full contract passes six. All three pass the paid and free cases." caption="Results of the six examples below. These are checks on three hand-written functions, not a model accuracy score." %}

[Download the Python exercise]({{ '/assets/examples/patch_review.py' | relative_url }}){: download="patch_review.py" } and run `python patch_review.py` with Python 3.10 or later. No API key or third-party package is needed.

| Total in cents | Orders | Expected result |
|---------------:|-------:|:----------------|
| 1,500 | 3 | 500 cents |
| 0 | 3 | 0 cents |
| 0 | 0 | No average |
| 900 | 0 | Reject |
| 300 | −1 | Reject |
| 100 | 3 | Exactly 100/3 cents |

The last row catches something unrelated to the original crash. Python’s ordinary division returns a floating-point approximation. It’s perfectly reasonable for a chart that immediately rounds the value. In this example I want the caller to choose when to round. Change that requirement and you should change the test.

## A similar error can need a different answer

Suppose a previous incident involved a percentage of tasks completed. With zero tasks scheduled, that team decided to show 100%: there’s nothing left to do. The exception and even the line of code could look almost identical to the shop’s average.

For retrieval, I’d keep the old patch alongside the reason it was accepted: the unit, the meaning of an empty input, an example that failed before the change and a case the change must leave alone. If those details aren’t available, I’d show the related incident to a reviewer and leave the repair undecided.

## A two-line pull request comment

> What should the report do with a cent of revenue and no orders?
> Can we add that case before accepting this patch?

Take a proposed fix and write down a slightly wrong version of it. Here, replace the explicit check for a nonzero total with `if count == 0: return None`. Then run the suite again.

If both versions pass, the suite hasn’t captured the distinction the reviewer cares about. Add the smallest input that separates them. For this function, **one cent and zero orders** will do.

That’s a small enough example to put in the pull request. Someone in finance can tell you whether it makes sense without reading a line of Python.

*References: [Python’s AST parser](https://docs.python.org/3/library/ast.html#ast.parse) and [rational arithmetic](https://docs.python.org/3/library/fractions.html).*
