#!/usr/bin/env python3
"""Print the reasoning variant for a model used by SlipCode.

Reads the models.dev catalogue JSON on stdin (the same source the web
client uses). Prints the highest variant by default, or the requested one
when it is still offered by the model; a stale request falls back to the
highest with a note on stderr. Prints "-" when the model exists but exposes
no reasoning-effort levels, or nothing when the model is unknown or the
catalogue cannot be parsed.
"""

from __future__ import annotations

import json
import sys

RANK = ("none", "minimal", "low", "medium", "high", "xhigh", "max")


def levels(model: str, text: str) -> list[str] | None:
    """Effort levels the model accepts, weakest first; None when unknown."""
    provider_id, sep, model_id = model.partition("/")
    if not sep:
        return None
    try:
        catalog = json.loads(text)
    except json.JSONDecodeError:
        return None
    if not isinstance(catalog, dict):
        return None
    provider = catalog.get(provider_id)
    if not isinstance(provider, dict):
        return None
    models = provider.get("models")
    if not isinstance(models, dict):
        return None
    entry = models.get(model_id)
    if not isinstance(entry, dict):
        return None

    found: set[str] = set()
    options = entry.get("reasoning_options")
    if isinstance(options, list):
        for option in options:
            if isinstance(option, dict) and option.get("type") == "effort":
                levels_value = option.get("values")
                if isinstance(levels_value, list):
                    found.update(v for v in levels_value if isinstance(v, str))
    return [name for name in RANK if name in found]


def choose(model: str, requested: str, text: str) -> str:
    values = levels(model, text)
    if values is None:
        return ""
    if not values:
        return "-"
    if requested and requested in values:
        return requested
    if requested:
        print(
            f"effort '{requested}' is not offered by {model}; using {values[-1]}",
            file=sys.stderr,
        )
    return values[-1]


def main() -> int:
    if len(sys.argv) not in (2, 3):
        print("usage: slipcode_max_variant.py MODEL [REQUESTED_VARIANT]", file=sys.stderr)
        return 2
    requested = sys.argv[2] if len(sys.argv) == 3 else ""
    print(choose(sys.argv[1], requested, sys.stdin.read()))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
