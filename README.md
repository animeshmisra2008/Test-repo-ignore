# Test-repo-ignore (SlipCode)

This repository contains **SlipCode**: a small, self-contained relay for running an AI
coding agent (OpenCode) inside GitHub Actions on an **encrypted prompt**, then returning
both the code changes and an **encrypted session transcript** to the user. The prompt is
sealed to the runner before it leaves the user's machine; the transcript is sealed to the
user before it leaves the runner. Neither side needs the other's private key.

The repository itself is otherwise empty: it has no application code, no package
manifest, no tests, and no license. Its entire contents are the automation described
below.

- Remote: `https://github.com/animeshmisra2008/Test-repo-ignore`
- Default branch: `main`
- History: a single commit, `E`, by Animesh Misra
- Public key material is committed under `.slipcode/`; private keys are never in the repo.

## Repository layout

```text
.github/workflows/slipcode.yml   GitHub Actions pipeline (agent + publish jobs)
.slipcode/runner.pub             Runner X25519 public key (prompt encryption target)
.slipcode/user.pub               User X25519 public key (transcript encryption target)
scripts/slipcode_seal.py         CLI for key generation and sealed-box encrypt/decrypt
scripts/slipcode_max_variant.py  Picks the highest reasoning variant for an OpenCode model
```

## How it works

1. A user generates an X25519 keypair and commits only the public half as
   `.slipcode/user.pub`.
2. The runner owns a separate keypair. Its public half is committed as
   `.slipcode/runner.pub`; its private half is stored in the GitHub Actions secret
   `SLIPCODE_RUNNER_KEY`.
3. The user encrypts their prompt to `runner.pub`, base64-encodes the sealed box, and
   manually dispatches the `slipcode` workflow with that ciphertext as `prompt_ct`.
4. The `agent` job decrypts the prompt in memory/on disk, runs
   `opencode run --auto` with the chosen model and its highest available reasoning
   variant, and captures the OpenCode session.
5. The agent's working-tree changes are exported as a binary git patch. The session
   export plus the agent log are tarred and sealed to `user.pub`.
6. Both files are uploaded as a workflow artifact (kept 7 days).
7. The `publish` job applies the patch to a per-run branch and pushes the sealed
   transcript to a separate, single-file, orphan branch.

```text
 user                         GitHub Actions agent                user
 ----                         --------------------                ----
 prompt.txt
   | seal to runner.pub
   v
 prompt.sealed --dispatch--> decrypt with runner private key
                              opencode run (model + max variant)
                              capture session + agent.log
                              git patch vs. base SHA
                                   |
                                   +--> changes.patch  --> branch slipcode/out/<run id>
                                   |
                                   +--> transcript.tgz
                                          | seal to user.pub
                                          v
                                   transcript.sealed --> orphan branch slipcode/log/<run id>
                                                              |
                                                              v
                                                    decrypt with user private key
```

## Workflow: `.github/workflows/slipcode.yml`

**Trigger:** `workflow_dispatch` only. There is no schedule, push, or pull-request
trigger.

**Inputs:**

| Input | Required | Description |
| --- | --- | --- |
| `prompt_ct` | yes | Sealed prompt, base64, sealed to `.slipcode/runner.pub` |
| `model` | no | Free model ID; defaults to `opencode/big-pickle` |
| `author_name` | no | Name to put on the commit |
| `author_email` | no | Email to put on the commit |

**Permissions:** top level and `agent` job have `contents: read`; only the `publish` job
has `contents: write`.

### Job `agent`

- Runs on `ubuntu-latest`, timeout 45 minutes.
- Checks out the repo with `persist-credentials: false`, so the `GITHUB_TOKEN` is not left
  in git configuration.
- Records the checkout commit as the `base` job output (`git rev-parse HEAD`).
- Installs Python 3.12, `pynacl==1.6.2`, and `opencode-ai@1.19.6` globally via npm.
- **prompt:** writes `SLIPCODE_RUNNER_KEY` and `prompt_ct` to files under `$RUNNER_TEMP`
  with `umask 077`, decrypts via `slipcode_seal.py open --base64`, then deletes the key
  and sealed prompt. An `EXIT` trap also removes both files on failure.
- **run:**
  - Fails if `opencode` is missing or the decrypted prompt is empty.
  - Uses `SLIPCODE_MODEL` or `opencode/big-pickle`.
  - Queries `opencode models --verbose` and pipes it through
    `slipcode_max_variant.py` to choose the highest reasoning variant. `-` means the model
    exists but has no variants (no `--variant` flag is passed); empty output means the
    model is unknown/unparsable and the step fails.
  - Runs `opencode run --auto --title "slipcode $GITHUB_RUN_ID" --model ...`
    `[--variant ...]` with the prompt, teeing stdout/stderr to `agent.log`. The agent's
    exit status is deliberately ignored (`|| true`).
  - Redirects `GITHUB_STEP_SUMMARY`, `GITHUB_ENV`, `GITHUB_OUTPUT`, and `GITHUB_PATH` to
    `/dev/null` while the agent runs.
  - Deletes the decrypted prompt afterwards.
- **transcript:**
  - Finds the OpenCode database with `opencode db path` (data directory under
    `XDG_DATA_HOME` or `~/.local/share`). Fails if it does not exist.
  - Looks up the session by title `slipcode <run id>` in SQLite; if not found, falls back
    to the most recent root session (`parent_id is null`).
  - Fails if no session is recorded.
  - Exports the session with `opencode export`, copies `agent.log`, and creates
    `transcript.tgz`.
  - Seals the tarball to `.slipcode/user.pub` (binary sealed box, no `--base64`).
  - Deletes the temporary export, tarball, log, the OpenCode database and its `-wal`/`-shm`
    files, and the OpenCode data directory.
- **patch:** stages everything (`git add -A`) and writes
  `git diff --cached --binary <base>` to `changes.patch`.
- Uploads artifact `slipcode-<run id>` containing `changes.patch` and
  `transcript.sealed`, with 7-day retention and failure if no files are found.

### Job `publish`

- Depends on `agent`, runs on `ubuntu-latest`, timeout 10 minutes, `contents: write`.
- Checks out the recorded base commit and downloads the artifact.
- Creates branch `slipcode/out/<run id>`.
  - Applies `changes.patch` if it is non-empty.
  - Commit identity defaults to `slipcode[bot] <slipcode@users.noreply.github.com>` unless
    `author_name` / `author_email` were supplied.
  - If anything is staged, commits `slipcode: run <run id>` and force-pushes the branch.
    If there are no changes, nothing is pushed for the output branch.
  - Force-push is intentional: re-running a workflow reuses the run id and replaces that
    per-run branch.
- Creates orphan branch `slipcode/log/<run id>` containing only `transcript.sealed` and
  commits `slipcode: sealed transcript <run id>`, force-pushing it.
- Nothing is merged into `main`; publication is always to these per-run branches.

### Outputs

| Output | Contents |
| --- | --- |
| Artifact `slipcode-<run id>` | `changes.patch` (binary git patch) and `transcript.sealed` |
| Branch `slipcode/out/<run id>` | One commit with the agent's changes, only if changes exist |
| Branch `slipcode/log/<run id>` | Orphan branch with a single `transcript.sealed` file |
| `transcript.tgz` (after decryption) | `session.json` (OpenCode session export) and `agent.log` |

## Cryptography and key management

`slipcode_seal.py` implements envelopes using **libsodium sealed boxes** via PyNaCl:

- Keys are raw **X25519** keys: 32 bytes, base64-encoded in text files (trailing newline
  is written by keygen and tolerated when reading, since whitespace is stripped before
  decoding).
- Payloads are sealed boxes with **48 bytes of overhead** and authenticate the ciphertext.
- Maximum payload size is **64 MiB** (`MAX_PAYLOAD`), enforced for both seal and open.
- Sealed boxes are anonymous: the recipient cannot identify the sender.
- There is no forward secrecy or replay protection; encryption only protects content.

Committed public keys:

```text
.slipcode/user.pub    orpOscLVeqhnM/mVJh0m92N+ccpC2GeB0vZv1LLyQEs=
.slipcode/runner.pub  6zD5Q1MRcqtCjDNVmwpA+ignmt0fX9kXAemu4EQ6+G8=
```

- The private key matching `runner.pub` must be the `SLIPCODE_RUNNER_KEY` repository
  secret, otherwise prompt decryption fails with an authentication error.
- The private key matching `user.pub` belongs to the user and must never be committed.
  Losing it makes all sealed transcripts unrecoverable.
- The workflow deletes decrypted prompts, the runner key, the OpenCode database, and
  temporary transcript files as soon as they are no longer needed.

## CLI: `scripts/slipcode_seal.py`

Requires Python 3 and PyNaCl (`pip install pynacl==1.6.2`). All writes are atomic
(temporary file plus `os.replace`) and create parent directories. Errors are printed as
`seal: <message>`.

```text
slipcode_seal.py keygen (--private PATH | --clipboard) --public PATH [--force]
slipcode_seal.py seal --key PUBKEY --in PLAINTEXT --out SEALED [--base64]
slipcode_seal.py open --key PRIVKEY --in SEALED --out PLAINTEXT [--base64]
```

### `keygen`

- Generates a fresh X25519 keypair.
- `--public` is required; `--private PATH` and `--clipboard` are mutually exclusive and
  one is required.
- Refuses to overwrite existing paths unless `--force` is given.
- With `--private`, writes the private key and sets mode `0600` on POSIX.
- With `--clipboard`, copies the private key instead of writing it. Clipboard support:
  `clip` (Windows), `pbcopy` (macOS), `wl-copy`, `xclip -selection clipboard`,
  `xsel --clipboard --input`, or `clip.exe` (WSL). The copy has a 5-second timeout. If it
  fails, the private key is printed to stdout as a fallback.

### `seal`

- Reads a public key file, validates it is 32 bytes after base64 decoding, encrypts the
  input file with a sealed box, and writes binary output (or base64 text with
  `--base64`, including a trailing newline).
- The input must be raw plaintext; `--base64` only affects the output.

### `open`

- Reads the private key and sealed input (base64 text with `--base64`, where embedded
  whitespace is ignored).
- Rejects sealed inputs shorter than 48 bytes.
- Fails with exit code 3 on authentication failure.
- The input size limit (64 MiB) applies after optional base64 decoding.

### Exit codes

| Code | Meaning |
| --- | --- |
| 0 | Success |
| 1 | File I/O error |
| 2 | Usage/validation error (also argparse errors) |
| 3 | Sealed-box authentication failed |

## CLI: `scripts/slipcode_max_variant.py`

Reads the output of `opencode models --verbose` on stdin and prints the best reasoning
variant for one model.

- Strips ANSI escape sequences.
- Finds the first line whose trimmed text equals the model ID.
- Parses subsequent lines as JSON up to the first line that is exactly `}`.
- Reads the `variants` object and selects the highest-ranked variant present, where the
  order is: `none` < `minimal` < `low` < `medium` < `high` < `xhigh` < `max`.
- Output:
  - the variant name when variants exist;
  - `-` when the model exists but has no variants or none of the ranked names;
  - nothing (empty output) when the model block is missing or not valid JSON.
- Requires exactly one argument (`MODEL`); otherwise prints usage and exits 2.

The workflow treats `-` as "run without `--variant`" and empty output as an error.

## Operating the pipeline

These commands are the intended usage implied by the scripts and workflow.

Runner setup (done once, on a trusted machine):

```sh
python scripts/slipcode_seal.py keygen \
  --public .slipcode/runner.pub \
  --private runner.key
gh secret set SLIPCODE_RUNNER_KEY < runner.key
# then remove runner.key from disk
```

User setup:

```sh
python scripts/slipcode_seal.py keygen \
  --public .slipcode/user.pub \
  --private user.key
# commit .slipcode/user.pub; keep user.key offline
```

Seal and dispatch a prompt:

```sh
python scripts/slipcode_seal.py seal \
  --key .slipcode/runner.pub \
  --in prompt.txt \
  --out prompt.sealed \
  --base64
gh workflow run slipcode.yml \
  -f prompt_ct="$(cat prompt.sealed)" \
  -f model="opencode/big-pickle"
```

Retrieve results for a run id:

```sh
# code changes, if any
git fetch origin slipcode/out/<run id>
git checkout -b slipcode-out origin/slipcode/out/<run id>

# sealed transcript
git fetch origin slipcode/log/<run id>
git show origin/slipcode/log/<run id>:transcript.sealed > transcript.sealed
python scripts/slipcode_seal.py open \
  --key user.key \
  --in transcript.sealed \
  --out transcript.tgz
tar -xzf transcript.tgz   # session.json and agent.log
```

Alternatively, download the run artifact `slipcode-<run id>` (7-day retention) instead of
fetching the log branch.

## Security properties and caveats

- **End-to-end encryption, not end-to-end trust:** the prompt ciphertext is confidential,
  but `workflow_dispatch` inputs are still recorded as inputs to the run. GitHub and
  anyone with access to the runner can see the ciphertext, not its content.
- **Transcript confidentiality:** the transcript branch and artifact expose only sealed
  ciphertext; only the holder of the private key for `user.pub` can decrypt them.
- **Sender anonymity:** sealed boxes reveal no sender identity.
- **Runner key scope:** `SLIPCODE_RUNNER_KEY` is exposed only to the prompt-decryption
  step; the key and plaintext prompt are deleted afterwards. The `agent` job runs with a
  read-only token and `persist-credentials: false`.
- **Agent output is untrusted:** the agent runs with `--auto` (no interactive approvals),
  has network access on the hosted runner, and can change any file in the checkout. Its
  diff is only pushed to a per-run branch and is never merged automatically, so review it
  before use.
- **Errors can be masked:** the agent's exit status is ignored, so a failed or partial run
  may still produce an empty or partial patch. Transcript capture is the step that fails
  the job if no session was created.
- **No forward secrecy / replay protection:** anyone who obtains the private keys can
  decrypt old transcripts, and a captured sealed prompt can be resubmitted.
- **Per-run branches are force-pushed:** re-running the same workflow replaces
  `slipcode/out/<run id>` and `slipcode/log/<run id>`.
- **Private keys must stay out of the repository:** only public keys belong in
  `.slipcode/`. The `keygen --clipboard` fallback prints the private key if clipboard
  access fails, so check for that before logging output.
- **Fixed tool versions:** the pipeline pins PyNaCl 1.6.2 and OpenCode 1.19.6, which
  supports the `opencode models --verbose`, `opencode db path`, and `opencode export`
  commands used here.

## Limitations and repository notes

- There is no application source, test suite, linter configuration, dependency manifest,
  or license in this repository.
- The workflow only runs on manual dispatch; it cannot be triggered by pushes or PRs.
- The default model `opencode/big-pickle` is a free OpenCode model and needs no provider
  credentials. Any model passed via `model` must be recognized by the installed OpenCode
  version.
- Workflow artifact retention is 7 days; branches persist until deleted.
- No concurrency controls are defined, so multiple runs can proceed in parallel with
  independent per-run branch names.
- The transcript contains the full OpenCode session JSON plus the raw agent log, so it may
  include prompts, tool output, file contents, and model reasoning.
