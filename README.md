# SlipCode

This repository is the GitHub Actions side of **SlipCode**, a small service that
lets a web client hand a coding task to an OpenCode agent without exposing the
prompt to GitHub. The client seals the prompt to the runner's public key; the
workflow runs the agent, publishes the resulting diff to a rolling review
branch, and seals the full transcript back to the user.

## How it works

1. The client seals the prompt with `scripts/slipcode_seal.py` and dispatches
   `slipcode.yml` with the sealed prompt (`prompt_ct`), plus an optional model
   and commit author.
2. The `agent` job checks out the default branch, unseals the prompt with the
   `SLIPCODE_RUNNER_KEY` secret, and runs `opencode run --auto` against it.
3. The transcript is sealed to the user's public key
   (`.github/slipcode/user.pub`) before it leaves the runner, and the working
   tree diff is captured relative to the trusted starting commit.
4. The `publish` job applies the patch to the `slipcode/work` branch, writes a
   model-generated commit message, and appends the sealed transcript to the
   orphan `slipcode/transcripts` branch.

Prompts, transcripts, and diffs travel as libsodium sealed boxes (X25519 +
XSalsa20-Poly1305). The runner only needs its own private key, the user only
needs theirs, and neither side learns the other's identity from the keys.

## Layout

| Path | Purpose |
| --- | --- |
| `.github/workflows/slipcode.yml` | Agent and publish workflow |
| `.github/slipcode/runner.pub` | Runner public key; prompts are sealed to it |
| `.github/slipcode/user.pub` | User public key; transcripts are sealed to it |
| `scripts/slipcode_seal.py` | Keygen, seal, and open sealed-box files |
| `scripts/slipcode_message.py` | Normalize the model-written commit and review JSON |
| `scripts/slipcode_max_variant.py` | Pick the highest reasoning variant for a model |
| `snake.py` | Terminal snake game, included for fun |

## Setup

Generate the runner keypair and keep the private half out of the repository:

```sh
python3 scripts/slipcode_seal.py keygen \
  --private runner.key \
  --public .github/slipcode/runner.pub
```

Store the contents of `runner.key` as the `SLIPCODE_RUNNER_KEY` repository
secret. Generate a user keypair the same way, commit only the public half to
`.github/slipcode/user.pub`, and keep the private half somewhere safe.

Seal a prompt for a run:

```sh
python3 scripts/slipcode_seal.py seal \
  --key .github/slipcode/runner.pub \
  --in prompt.txt \
  --out prompt.sealed \
  --base64
```

After a run finishes, open the sealed transcript from the
`slipcode/transcripts` branch:

```sh
python3 scripts/slipcode_seal.py open \
  --key user.key \
  --in transcript.sealed \
  --out transcript.tgz
```

The workflow needs no provider credentials for the default free model
(`opencode/big-pickle`); `pynacl` and `opencode-ai` are installed inside the
job.

## Snake game

A small curses snake game lives in `snake.py`:

```sh
python3 snake.py
```

- Move with the arrow keys or `w`/`a`/`s`/`d`.
- `p` pauses, `q` quits, and `r` restarts after game over.
- Eat `*` to grow; the game speeds up as your score rises.

It uses only the Python standard library. On Windows, install
`windows-curses` first (`pip install windows-curses`).
