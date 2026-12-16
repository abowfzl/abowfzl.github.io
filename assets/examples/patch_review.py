"""A small offline exercise. Run with Python 3.10+; no model or network required."""
from fractions import Fraction


def silence(total, count):
    return total / count if count else 0


def missing_only(total, count):
    return total / count if count else None


def enforce_contract(total, count):
    if count < 0 or (count == 0 and total != 0):
        raise ValueError("Inconsistent batch")
    return Fraction(total, count) if count else None


# Inputs are a non-negative total in cents and a count of orders.
# An empty batch is different from a batch of free orders.
cases = [
    ("paid", 1500, 3, 500),
    ("free", 0, 3, 0),
    ("empty", 0, 0, None),
    ("inconsistent", 900, 0, ValueError),
    ("negative count", 300, -1, ValueError),
    ("fractional cent", 100, 3, Fraction(100, 3)),
]


def evaluate(candidate, tests):
    failures = []
    for label, total, count, expected in tests:
        try:
            actual = candidate(total, count)
        except (ValueError, ZeroDivisionError) as error:
            actual = type(error)
        if actual != expected:
            failures.append(label)
    return failures


if __name__ == "__main__":
    for candidate in (silence, missing_only, enforce_contract):
        failures = evaluate(candidate, cases)
        print(f"{candidate.__name__}: {len(cases) - len(failures)}/{len(cases)}",
              ", ".join(failures))
    assert not evaluate(enforce_contract, cases)
    assert evaluate(silence, cases) == [
        "empty", "inconsistent", "negative count", "fractional cent"
    ]
    assert evaluate(missing_only, cases) == [
        "inconsistent", "negative count", "fractional cent"
    ]
