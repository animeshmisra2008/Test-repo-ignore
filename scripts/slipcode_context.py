#!/usr/bin/env python3
"""Prepare the project context handed to the agent on every run.

The browser seals the task and the decrypted project context together as a
small JSON envelope. This helper splits that payload into the prompt the
agent receives and the context file it reads first, and later keeps the
updated context within the size budget before the workflow seals it back to
the user's key. Plain prompts from older clients are accepted as-is.

Nothing here prints the prompt or the context.
"""

from __future__ import annotations

import argparse
import json
import pathlib

ENVELOPE_VERSION = 1
DEFAULT_LIMIT = 16000
PLACEHOLDER = "(No project context has been recorded yet. This is the first run.)"
TRUNCATION_NOTE = "(Truncated to fit the context budget.)"


def split(raw: str) -> tuple[str, str]:
    """Return (prompt, context) from an envelope or a legacy plain prompt."""
    try:
        data = json.loads(raw)
    except ValueError:
        data = None
    if (
        isinstance(data, dict)
        and data.get("version") == ENVELOPE_VERSION
        and isinstance(data.get("prompt"), str)
    ):
        context = data.get("context")
        return data["prompt"], context.strip() if isinstance(context, str) else ""
    return raw, ""


def context_text(context: str) -> str:
    """The exact file content the agent starts from."""
    stripped = context.strip()
    return f"{stripped}\n" if stripped else f"{PLACEHOLDER}\n"


def fit(text: str, limit: int = DEFAULT_LIMIT) -> str:
    """Trim text to at most limit characters at a line boundary."""
    if len(text) <= limit:
        return text
    cut = text.rfind("\n", 0, limit)
    if cut < 1:
        cut = limit
    kept = text[:cut].rstrip()
    return f"{kept}\n\n{TRUNCATION_NOTE}\n" if kept else f"{TRUNCATION_NOTE}\n"


def cmd_split(args: argparse.Namespace) -> int:
    raw = pathlib.Path(args.infile).read_text(encoding="utf-8")
    prompt, context = split(raw)
    pathlib.Path(args.prompt).write_text(prompt, encoding="utf-8")
    context_path = pathlib.Path(args.context)
    context_path.parent.mkdir(parents=True, exist_ok=True)
    context_path.write_text(context_text(context), encoding="utf-8")
    return 0


def cmd_fit(args: argparse.Namespace) -> int:
    path = pathlib.Path(args.file)
    path.write_text(fit(path.read_text(encoding="utf-8"), args.limit), encoding="utf-8")
    return 0


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest="command", required=True)
    split_cmd = sub.add_parser("split", help="split the payload into prompt and context files")
    split_cmd.add_argument("--in", dest="infile", required=True)
    split_cmd.add_argument("--prompt", required=True)
    split_cmd.add_argument("--context", required=True)
    split_cmd.set_defaults(func=cmd_split)
    fit_cmd = sub.add_parser("fit", help="trim an updated context to the size budget")
    fit_cmd.add_argument("--file", required=True)
    fit_cmd.add_argument("--limit", type=int, default=DEFAULT_LIMIT)
    fit_cmd.set_defaults(func=cmd_fit)
    args = parser.parse_args(argv)
    return args.func(args)


if __name__ == "__main__":
    raise SystemExit(main())
