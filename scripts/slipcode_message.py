#!/usr/bin/env python3
"""Turn the agent's concluding message into SlipCode's result file.

The agent already ends a run with its own summary of what it did, so no
second model call is made. This script cleans that text, redacts obvious
credentials, derives a commit subject from its first line, and attaches
per-file line counts from ``git diff --numstat -z`` (plus A/M/D letters from
``git diff --name-status -z``).
"""

from __future__ import annotations

import argparse
import json
import re
from pathlib import Path

ANSI = re.compile(r"\x1b\[[0-9;?]*[ -/]*[@-~]")
CONTROL = re.compile(r"[\x00-\x08\x0b\x0c\x0e-\x1f\x7f]")
SECRET = re.compile(
    r"(?:"
    r"gh[pousr]_[A-Za-z0-9]{20,}"
    r"|github_pat_[A-Za-z0-9_]{20,}"
    r"|-----BEGIN [A-Z ]*PRIVATE KEY-----.*?-----END [A-Z ]*PRIVATE KEY-----"
    r"|(?i:(?:api[_-]?key|token|secret|password|passwd)\s*[:=]\s*)\S{8,}"
    r"|(?<![A-Za-z0-9+/])[A-Za-z0-9+/]{43}=(?![A-Za-z0-9+/=])"
    r")",
    re.S,
)

SUBJECT_LIMIT = 72
BODY_LIMIT = 12000
DEFAULT_SUBJECT = "Apply SlipCode changes"
DEFAULT_BODY = "Automated changes from SlipCode."


def _clean(text: str) -> str:
    text = ANSI.sub("", text).replace("\r\n", "\n").replace("\r", "\n")
    text = CONTROL.sub("", text)
    return "\n".join(line.rstrip() for line in text.splitlines()).strip()


def _redact(text: str) -> str:
    return SECRET.sub("[redacted]", text)


def conclusion(raw: str) -> str:
    """The agent's message, cleaned and redacted, capped at BODY_LIMIT."""
    text = _redact(_clean(raw))
    if len(text) > BODY_LIMIT:
        text = text[:BODY_LIMIT].rsplit("\n", 1)[0].rstrip()
    return text or DEFAULT_BODY


def subject(text: str) -> str:
    """A commit subject from the first meaningful line of the conclusion."""
    for line in text.splitlines():
        line = " ".join(line.split())
        line = line.strip("`'\"*#-> ").strip()
        if not line:
            continue
        if len(line) > SUBJECT_LIMIT:
            line = line[:SUBJECT_LIMIT]
            if " " in line:
                line = line.rsplit(" ", 1)[0]
            line = line.rstrip(" .,:;-")
        return line or DEFAULT_SUBJECT
    return DEFAULT_SUBJECT


def read_numstat(path: str) -> list[dict[str, object]]:
    """Turn ``git diff --numstat -z --no-renames`` output into file records."""
    try:
        raw = Path(path).read_bytes()
    except OSError:
        return []

    files: list[dict[str, object]] = []
    seen: set[str] = set()
    for record in raw.split(b"\0"):
        if not record:
            continue
        parts = record.split(b"\t", 2)
        if len(parts) != 3:
            continue
        additions_raw, deletions_raw, name = parts
        path_text = name.decode("utf-8", "replace").strip()
        if not path_text or path_text in seen:
            continue
        binary = additions_raw == b"-" or deletions_raw == b"-"
        try:
            additions = 0 if binary else int(additions_raw)
            deletions = 0 if binary else int(deletions_raw)
        except ValueError:
            continue
        seen.add(path_text)
        files.append(
            {
                "path": path_text,
                "additions": additions,
                "deletions": deletions,
                "binary": binary,
            }
        )
    files.sort(key=lambda item: str(item["path"]))
    return files


def read_name_status(path: str) -> dict[str, str]:
    """Turn ``git diff --name-status -z --no-renames`` output into path -> letter."""
    try:
        raw = Path(path).read_bytes()
    except OSError:
        return {}

    # With -z git terminates both the status and the path with NUL; without
    # it, status and path share a line separated by a tab. Normalizing tabs
    # to NULs makes both shapes a flat sequence of (status, path) tokens.
    tokens = [token.strip() for token in raw.replace(b"\t", b"\0").split(b"\0")]
    tokens = [token for token in tokens if token]
    statuses: dict[str, str] = {}
    for index in range(0, len(tokens) - 1, 2):
        letter = tokens[index].decode("utf-8", "replace")[:1].upper()
        path_text = tokens[index + 1].decode("utf-8", "replace").strip()
        if letter and path_text:
            statuses[path_text] = letter
    return statuses


def build(
    raw: str,
    fallback_subject: str = DEFAULT_SUBJECT,
    numstat: str | None = None,
    name_status: str | None = None,
) -> dict[str, object]:
    body = conclusion(raw)
    cleaned = _redact(_clean(raw))
    result: dict[str, object] = {
        "subject": subject(cleaned) if cleaned else fallback_subject,
        "body": body,
    }
    if numstat:
        files = read_numstat(numstat)
        if name_status:
            statuses = read_name_status(name_status)
            for record in files:
                letter = statuses.get(str(record["path"]))
                if letter:
                    record["status"] = letter
        result["files"] = files
    return result


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--conclusion", required=True, help="the agent's final message")
    parser.add_argument("--out", required=True, help="message.json to write")
    parser.add_argument("--fallback-subject", default=DEFAULT_SUBJECT)
    parser.add_argument(
        "--numstat",
        help="git diff --numstat -z --no-renames output for per-file line counts",
    )
    parser.add_argument(
        "--name-status",
        help="git diff --name-status -z --no-renames output for per-file A/M/D letters",
    )
    args = parser.parse_args(argv)

    try:
        raw = Path(args.conclusion).read_text(encoding="utf-8", errors="replace")
    except OSError:
        raw = ""

    result = build(raw, args.fallback_subject, args.numstat, args.name_status)
    output = Path(args.out)
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
