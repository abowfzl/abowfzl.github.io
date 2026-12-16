"""Run with Python 3.10+ to compare three fictional settlement reports.

The snapshots are tiny, immutable fixtures. Printing a report stands in for
publishing it: this module never sends mail or writes to a financial system.
"""

import json

SNAPSHOTS = {
    "ledger/2026-05-12/v1": (("A", 1200), ("B", 800), ("C", 500)),
    "ledger/2026-05-12/v2": (("A", 1200), ("B", 800), ("C", 400)),
    "settlement/2026-05-12/v1": (("A", 1200), ("C", 500)),
    "settlement/2026-05-12/v2": (("A", 1200), ("B", 800), ("C", 500)),
}

# Revision names refer to a pair of immutable versions, never to "latest".
REVISIONS = {
    "original": ("v1", "v1"),
    "corrected": ("v1", "v2"),
    "restated": ("v2", "v2"),
}


def read_manifest(manifest_id):
    ledger, provider = REVISIONS[manifest_id]
    return {
        "business_date": "2026-05-12",
        "currency": "USD",
        "ledger_snapshot": f"ledger/2026-05-12/{ledger}",
        "provider_file": f"settlement/2026-05-12/{provider}",
        "matching_rules": "v3",
    }


def validate_snapshot(manifest, source):
    key = manifest[source]
    seen = set()
    for payment_id, cents in SNAPSHOTS[key]:
        if payment_id in seen:
            raise ValueError(f"{key}: duplicate payment {payment_id}")
        if type(cents) is not int:
            raise ValueError(f"{key}: expected integer cents")
        seen.add(payment_id)
    return key


def reconcile(manifest, ledger, settlement):
    if (ledger, settlement) != (manifest["ledger_snapshot"], manifest["provider_file"]):
        raise ValueError("Inputs do not match the manifest")
    if manifest["matching_rules"] != "v3" or manifest["currency"] != "USD":
        raise ValueError("This example only handles v3 rules and USD")
    left = dict(SNAPSHOTS[ledger])
    right = dict(SNAPSHOTS[settlement])
    # Match individual payments. Equal totals can hide offsetting mistakes.
    differences = [
        {"id": key, "ledger": left.get(key), "provider": right.get(key)}
        for key in sorted(left.keys() | right.keys())
        if left.get(key) != right.get(key)
    ]
    return {
        "inputs": manifest,
        "ledger_minus_provider_cents": sum(left.values()) - sum(right.values()),
        "differences": differences,
    }


def show_revision(result):
    print(json.dumps(result, indent=2, sort_keys=True))


def run(manifest_id):
    manifest = read_manifest(manifest_id)
    ledger = validate_snapshot(manifest, "ledger_snapshot")
    settlement = validate_snapshot(manifest, "provider_file")
    return reconcile(manifest, ledger, settlement)


if __name__ == "__main__":
    for name in REVISIONS:
        print(name)
        show_revision(run(name))
