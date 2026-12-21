#!/usr/bin/env python3
"""Drive one SlipCode agent run through OpenCode's ACP mode.

``opencode run`` cancels any question form it sees, so it cannot support
questions. ``opencode acp`` is the official client protocol instead: it turns
question forms into ``elicitation/create`` requests and permission checks into
``session/request_permission`` requests, and a script can answer both.

The driver starts ``opencode acp``, sends the prompt, and while the turn runs:

- answers permission requests with "once" (the inline permissions policy in
  ``OPENCODE_CONFIG_CONTENT`` still enforces every deny rule server-side);
- publishes question forms as ``question.json`` (the workflow's live-thinking
  step seals it into the check-run snapshot the website polls);
- polls the ``slipcode/data`` branch for a sealed answer the browser writes,
  unseals it with the runner key, and replies to the form;
- falls back to a "proceed with your best assumption" answer when no answer
  arrives before the timeout, so a run never hangs on a question.

Only the parts the runner really needs live here: JSON-RPC over stdio, the
answer-file contract, and the exit status.
"""

from __future__ import annotations

import argparse
import base64
import json
import os
import queue
import subprocess
import sys
import threading
import time
import urllib.error
import urllib.request
from pathlib import Path

from nacl.exceptions import CryptoError
from nacl.public import PrivateKey, SealedBox

PROTOCOL_VERSION = 1
DATA_BRANCH = "slipcode/data"
ANSWER_DIR = ".slipcode/answers"
DEFAULT_TIMEOUT = 300
DEFAULT_MAX_QUESTIONS = 3
POLL_SECONDS = 8
PROCEED_TEXT = (
    "No answer arrived. Proceed with your best assumption and state it clearly "
    "in your final summary."
)


class DriverError(Exception):
    """A failure that should fail the run with a readable message."""


# --------------------------------------------------------------------------
# Sealed answers
# --------------------------------------------------------------------------


def unseal_answer(private_key_b64: str, sealed_b64: str) -> dict[str, object]:
    """Decrypt the browser-written answer file.

    The file holds base64 text of a libsodium sealed box containing JSON
    ``{"action": "accept"|"cancel", "content": {field: value}}``.
    """
    try:
        private = PrivateKey(base64.b64decode("".join(private_key_b64.split()), validate=True))
        sealed = base64.b64decode("".join(sealed_b64.split()), validate=True)
        payload = SealedBox(private).decrypt(sealed)
        data = json.loads(payload.decode("utf-8"))
    except (CryptoError, ValueError, UnicodeDecodeError) as exc:
        raise DriverError(f"could not unseal the answer: {exc}") from None
    if not isinstance(data, dict):
        raise DriverError("the answer file is not a JSON object")
    action = data.get("action")
    if action not in ("accept", "cancel"):
        raise DriverError("the answer file has no valid action")
    content = data.get("content")
    if content is not None and not isinstance(content, dict):
        raise DriverError("the answer content is not an object")
    answer: dict[str, object] = {"action": action, "content": content or {}}
    form_id = data.get("formID")
    if form_id is not None:
        if not isinstance(form_id, str):
            raise DriverError("the answer form id is not a string")
        answer["formID"] = form_id
    return answer


def valid_value(value: object) -> bool:
    if isinstance(value, (str, int, float, bool)):
        return True
    return isinstance(value, list) and all(isinstance(item, str) for item in value)


def sanitize_content(schema: dict[str, object], content: dict[str, object]) -> dict[str, object]:
    """Keep only schema properties with values the form can accept."""
    properties = schema.get("properties")
    allowed = set(properties) if isinstance(properties, dict) else set()
    clean: dict[str, object] = {}
    for key, value in content.items():
        if key not in allowed or not valid_value(value):
            continue
        if key.endswith("_custom") and not isinstance(value, str):
            continue
        clean[key] = value
    return clean


def proceed_content(schema: dict[str, object]) -> dict[str, object]:
    """A synthetic answer that keeps the turn going when nobody replies."""
    properties = schema.get("properties")
    content: dict[str, object] = {}
    if not isinstance(properties, dict):
        return content
    for key, raw in properties.items():
        if not isinstance(raw, dict):
            continue
        if str(key).endswith("_custom"):
            continue
        if raw.get("type") == "array":
            content[key] = [PROCEED_TEXT]
        else:
            content[key] = PROCEED_TEXT
    return content


# --------------------------------------------------------------------------
# GitHub reads: the sealed answer on the data branch
# --------------------------------------------------------------------------


def github_get(token: str, path: str) -> dict[str, object] | None:
    request = urllib.request.Request(
        f"https://api.github.com{path}",
        headers={
            "Authorization": f"Bearer {token}",
            "Accept": "application/vnd.github+json",
            "X-GitHub-Api-Version": "2022-11-28",
            "User-Agent": "slipcode-agent",
        },
    )
    try:
        with urllib.request.urlopen(request, timeout=30) as response:
            return json.load(response)
    except urllib.error.HTTPError as exc:
        if exc.code == 404:
            return None
        raise DriverError(f"GitHub read failed: {exc.code} {exc.reason}") from None
    except (urllib.error.URLError, TimeoutError, ValueError) as exc:
        raise DriverError(f"GitHub read failed: {exc}") from None


def read_answer_file(token: str, repo: str, run_id: str) -> str | None:
    path = f"/repos/{repo}/contents/{ANSWER_DIR}/{run_id}.sealed?ref={DATA_BRANCH}"
    data = github_get(token, path)
    if not data or data.get("type") != "file":
        return None
    content = data.get("content")
    if not isinstance(content, str):
        return None
    try:
        return base64.b64decode(content.replace("\n", "")).decode("utf-8")
    except ValueError:
        return None


# --------------------------------------------------------------------------
# ACP client over stdio
# --------------------------------------------------------------------------


def final_message(updates: list[dict[str, object]]) -> str:
    """The last non-empty assistant message from ACP session/update events.

    Chunks stream per message and carry a messageId; intermediate messages are
    commentary, and the last one is the agent's conclusion.
    """
    messages: list[tuple[str, list[str]]] = []
    for params in updates:
        update = params.get("update")
        if not isinstance(update, dict) or update.get("sessionUpdate") != "agent_message_chunk":
            continue
        content = update.get("content")
        text = content.get("text") if isinstance(content, dict) else None
        if not isinstance(text, str):
            continue
        message_id = str(update.get("messageId") or "")
        if not messages or messages[-1][0] != message_id:
            messages.append((message_id, []))
        messages[-1][1].append(text)
    for _, chunks in reversed(messages):
        text = "".join(chunks).strip()
        if text:
            return text
    return ""


class Acp:
    """Minimal JSON-RPC client for `opencode acp` (NDJSON on stdin/stdout)."""

    def __init__(self, command: list[str], cwd: str, env: dict[str, str], log_path: Path) -> None:
        self.log = log_path.open("wb")
        self.process = subprocess.Popen(
            command,
            cwd=cwd,
            env=env,
            stdin=subprocess.PIPE,
            stdout=subprocess.PIPE,
            stderr=self.log,
        )
        self.messages: queue.Queue[dict[str, object]] = queue.Queue()
        self.updates: list[dict[str, object]] = []
        self.next_id = 0
        self.closed = False
        threading.Thread(target=self._read, daemon=True).start()

    def _read(self) -> None:
        assert self.process.stdout is not None
        for raw in self.process.stdout:
            line = raw.decode("utf-8", "replace").strip()
            if not line:
                continue
            try:
                message = json.loads(line)
            except ValueError:
                continue
            if isinstance(message, dict):
                self.messages.put(message)
        self.messages.put({"__closed__": True})

    def send(self, payload: dict[str, object]) -> None:
        if self.closed or self.process.stdin is None:
            raise DriverError("the OpenCode ACP connection is closed")
        data = (json.dumps(payload) + "\n").encode("utf-8")
        try:
            self.process.stdin.write(data)
            self.process.stdin.flush()
        except (BrokenPipeError, OSError):
            self.closed = True
            raise DriverError("OpenCode ACP exited unexpectedly") from None

    def respond(self, message_id: object, result: object) -> None:
        self.send({"jsonrpc": "2.0", "id": message_id, "result": result})

    def notify(self, method: str, params: dict[str, object]) -> None:
        self.send({"jsonrpc": "2.0", "method": method, "params": params})

    def request(self, method: str, params: dict[str, object], on_request=None):
        message_id = f"slipcode-{self.next_id}"
        self.next_id += 1
        self.send({"jsonrpc": "2.0", "id": message_id, "method": method, "params": params})
        while True:
            try:
                message = self.messages.get(timeout=120)
            except queue.Empty:
                raise DriverError(f"timed out waiting for {method}") from None
            if message.get("__closed__"):
                raise DriverError(f"OpenCode exited while handling {method}")
            kind = message.get("method")
            if kind and message.get("id") is not None:
                if on_request is None:
                    self.send(
                        {
                            "jsonrpc": "2.0",
                            "id": message["id"],
                            "error": {"code": -32601, "message": "not supported"},
                        }
                    )
                else:
                    on_request(message)
                continue
            if kind:
                if kind == "session/update":
                    params_raw = message.get("params")
                    if isinstance(params_raw, dict):
                        self.updates.append(params_raw)
                continue
            if message.get("id") != message_id:
                continue
            error = message.get("error")
            if isinstance(error, dict):
                raise DriverError(f"{method} failed: {error.get('message') or error}")
            return message.get("result")

    def all_text(self) -> str:
        """Every streamed assistant text chunk, in order."""
        chunks: list[str] = []
        for params in self.updates:
            update = params.get("update")
            if not isinstance(update, dict):
                continue
            if update.get("sessionUpdate") == "agent_message_chunk":
                content = update.get("content")
                if isinstance(content, dict) and isinstance(content.get("text"), str):
                    chunks.append(content["text"])
        return "".join(chunks)

    def text_tail(self, limit: int = 1600) -> str:
        """The last streamed assistant text, for the step log."""
        return self.all_text()[-limit:]

    def final_text(self) -> str:
        """The last non-empty assistant message: the agent's conclusion."""
        return final_message(self.updates)

    def close(self) -> None:
        self.closed = True
        try:
            if self.process.stdin is not None:
                self.process.stdin.close()
        except OSError:
            pass
        try:
            self.process.wait(timeout=10)
        except subprocess.TimeoutExpired:
            self.process.kill()
        self.log.close()


# --------------------------------------------------------------------------
# The run
# --------------------------------------------------------------------------


def split_model(reference: str) -> tuple[str, str | None]:
    """``provider/model`` or ``provider/model#variant`` -> (model, variant)."""
    base, _, variant = reference.partition("#")
    return base, variant or None


def write_question(path: Path, payload: dict[str, object] | None) -> None:
    try:
        if payload is None:
            path.unlink(missing_ok=True)
            return
        tmp = path.with_name(path.name + ".tmp")
        tmp.write_text(json.dumps(payload, ensure_ascii=False), encoding="utf-8")
        os.replace(tmp, path)
    except OSError:
        pass


def relay_question(
    driver: Acp,
    message: dict[str, object],
    args: argparse.Namespace,
    question_file: Path,
    state: dict[str, int],
) -> None:
    params = message.get("params")
    if not isinstance(params, dict):
        driver.respond(message.get("id"), {"action": "cancel"})
        return
    schema = params.get("requestedSchema")
    schema = schema if isinstance(schema, dict) else {}
    message_text = params.get("message") if isinstance(params.get("message"), str) else ""
    tool_call = params.get("toolCallId")
    form_id = tool_call if isinstance(tool_call, str) and tool_call else f"acp-{message.get('id')}"

    state["asked"] += 1
    if state["asked"] > args.max_questions:
        driver.respond(
            message.get("id"),
            {"action": "accept", "content": proceed_content(schema)},
        )
        return

    write_question(
        question_file,
        {"id": form_id, "message": message_text, "schema": schema},
    )
    print(f"question {form_id} published; waiting up to {args.answer_timeout}s", flush=True)

    token = os.environ.get("GH_TOKEN", "")
    private_key = os.environ.get("SLIPCODE_RUNNER_KEY", "")
    deadline = time.time() + args.answer_timeout
    outcome: dict[str, object] | None = None
    while time.time() < deadline:
        sealed = None
        if token and private_key:
            try:
                sealed = read_answer_file(token, args.repo, args.run_id)
            except DriverError as exc:
                print(f"answer poll failed: {exc}", file=sys.stderr, flush=True)
        if sealed:
            try:
                answer = unseal_answer(private_key, sealed)
            except DriverError as exc:
                print(f"ignoring answer for {form_id}: {exc}", file=sys.stderr, flush=True)
            else:
                # The browser names the question it answers; a file for an
                # earlier question in the same run is stale and ignored.
                target = answer.get("formID")
                if target is not None and target != form_id:
                    answer = {}
                if answer:
                    content = sanitize_content(schema, answer["content"])  # type: ignore[arg-type]
                    outcome = {"action": answer["action"], "content": content}
                    break
        time.sleep(POLL_SECONDS)

    if outcome is None:
        print(f"question {form_id} timed out; asking the agent to proceed", flush=True)
        outcome = {"action": "accept", "content": proceed_content(schema)}
    driver.respond(message.get("id"), outcome)
    write_question(question_file, None)


def child_env() -> dict[str, str]:
    """The environment the agent runs in: no GitHub token, no runner key."""
    env = dict(os.environ)
    for name in ("GH_TOKEN", "GITHUB_TOKEN", "SLIPCODE_RUNNER_KEY"):
        env.pop(name, None)
    return env


def run(args: argparse.Namespace) -> int:
    prompt = Path(args.prompt).read_text(encoding="utf-8")
    model, variant = split_model(args.model)
    question_file = Path(args.question_file)
    exit_file = Path(args.exit_file)
    question_file.unlink(missing_ok=True)

    driver = Acp([args.opencode, "acp"], cwd=os.getcwd(), env=child_env(), log_path=Path(args.log))
    try:
        driver.request(
            "initialize",
            {
                "protocolVersion": PROTOCOL_VERSION,
                "clientCapabilities": {"elicitation": {"form": {}}},
            },
        )
        created = driver.request("session/new", {"cwd": os.getcwd(), "mcpServers": []})
        session_id = created.get("sessionId") if isinstance(created, dict) else None
        if not isinstance(session_id, str) or not session_id:
            raise DriverError("OpenCode did not return a session id")
        print(f"session {session_id}", flush=True)

        driver.request(
            "session/set_config_option",
            {"sessionId": session_id, "configId": "model", "value": model},
        )
        if variant:
            driver.request(
                "session/set_config_option",
                {"sessionId": session_id, "configId": "effort", "value": variant},
            )
            print(f"model {model} (effort {variant})", flush=True)
        else:
            print(f"model {model}", flush=True)

        state = {"asked": 0}

        def on_request(message: dict[str, object]) -> None:
            method = message.get("method")
            if method == "session/request_permission":
                driver.respond(
                    message.get("id"),
                    {"outcome": {"outcome": "selected", "optionId": "once"}},
                )
            elif method == "elicitation/create":
                relay_question(driver, message, args, question_file, state)
            else:
                driver.send(
                    {
                        "jsonrpc": "2.0",
                        "id": message["id"],
                        "error": {"code": -32601, "message": "not supported"},
                    }
                )

        try:
            result = driver.request(
                "session/prompt",
                {"sessionId": session_id, "prompt": [{"type": "text", "text": prompt}]},
                on_request=on_request,
            )
        except DriverError as exc:
            print(f"slipcode-agent: {exc}", file=sys.stderr, flush=True)
            raise
        stop = result.get("stopReason") if isinstance(result, dict) else None
        print(f"prompt finished: {stop} after {len(driver.updates)} updates", flush=True)
        tail = driver.text_tail()
        if tail:
            print(tail, flush=True)
        return 0 if stop == "end_turn" else 1
    finally:
        # The agent's own closing message is SlipCode's result: no second
        # model call summarizes the diff. Keep the tail, at a line boundary.
        conclusion = driver.final_text() or driver.all_text().strip()
        if len(conclusion) > args.conclusion_limit:
            conclusion = conclusion[-args.conclusion_limit :]
            cut = conclusion.find("\n")
            if cut != -1:
                conclusion = conclusion[cut + 1 :]
        Path(args.conclusion_file).write_text(conclusion + "\n" if conclusion else "", encoding="utf-8")
        write_question(question_file, None)
        driver.close()


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest="command", required=True)
    run_cmd = sub.add_parser("run", help="drive one ACP prompt")
    run_cmd.add_argument("--prompt", required=True)
    run_cmd.add_argument("--model", required=True, help="provider/model or provider/model#variant")
    run_cmd.add_argument("--question-file", required=True)
    run_cmd.add_argument("--conclusion-file", required=True)
    run_cmd.add_argument("--conclusion-limit", type=int, default=12000)
    run_cmd.add_argument("--exit-file", required=True)
    run_cmd.add_argument("--log", required=True)
    run_cmd.add_argument("--repo", required=True, help="owner/name for answer polling")
    run_cmd.add_argument("--run-id", required=True, help="workflow run id naming the answer file")
    run_cmd.add_argument("--answer-timeout", type=int, default=DEFAULT_TIMEOUT)
    run_cmd.add_argument("--max-questions", type=int, default=DEFAULT_MAX_QUESTIONS)
    run_cmd.add_argument("--opencode", default="opencode")
    args = parser.parse_args(argv)
    exit_file = Path(args.exit_file)
    try:
        code = run(args)
    except DriverError as exc:
        print(f"slipcode-agent: {exc}", file=sys.stderr)
        code = 1
    exit_file.write_text(f"{code}\n", encoding="utf-8")
    return code


if __name__ == "__main__":
    raise SystemExit(main())
