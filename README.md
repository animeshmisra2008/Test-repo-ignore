# Classic Arcade — 5 Classic Games

Five timeless games in a single web page. Pick one from the menu and play —
no install, no build step, and no internet connection needed.

## How to play

Open [`games.html`](games.html) in any modern browser (for example by
double-clicking the file). You will see the **Classic Arcade** menu with
five game cards. Click a card to start that game, and use the **← Menu**
button at the top left — or press `Esc` — to return to the menu at any time.

Best scores and wins are saved automatically in your browser's
`localStorage`, so they are still shown on the menu cards next time you open
the page. Clearing your browser storage resets them.

## The five games

### 1. Snake

Eat the apples to grow longer — but don't hit the walls or bite your own
tail. Each apple is worth 10 points and the snake speeds up slightly with
every one eaten, down to a maximum speed. Filling the entire board wins.

- **Controls:** arrow keys or `W` `A` `S` `D` to steer, `Space` or `P` to
  pause, `R` to restart. On touch screens, on-screen arrow buttons appear.
- **Goal:** survive as long as possible and beat your best score.

### 2. Tetris

Stack the falling tetrominoes (I, J, L, O, S, T and Z pieces) to complete
horizontal lines. Completed lines clear, and clearing more lines at once
scores more: 100 / 300 / 500 / 800 points multiplied by your current level.
Every 10 lines raises the level and makes the pieces fall faster.

- **Controls:** `←` / `→` move, `↑` or `X` rotate clockwise, `Z` rotate
  counter-clockwise, `↓` soft drop, `Space` hard drop, `P` pause, `R`
  restart. On touch screens, on-screen buttons appear.
- **Features:** 7-bag piece randomizer, next-piece preview, ghost piece
  showing where the current piece will land, wall kicks, and a short lock
  delay that gives you a moment to adjust a piece before it settles.
- **Goal:** clear as many lines as you can before the stack reaches the top.

### 3. Breakout

Bounce the ball off your paddle to smash every brick. Bricks in the top
rows are worth more points. You start with 3 lives, and clearing a board
takes you to a faster next level with more rows of bricks.

- **Controls:** move the paddle with the mouse, by dragging, or with
  `←` / `→` (or `A` / `D`); click, tap, or press `Space` to launch the
  ball; `P` pause, `R` restart.
- **Goal:** clear every level without letting the ball past your paddle —
  where the ball hits the paddle steers its angle.

### 4. Pong

The original arcade duel: you (left paddle) against the computer (right
paddle). First player to **7 points** wins the match. The ball speeds up
during rallies, and the CPU is deliberately beatable — it tracks the ball
with a small built-in error.

- **Controls:** `W` / `S` or `↑` / `↓` to move, or drag on the board;
  `Space` to serve; `P` pause, `R` restart.
- **Goal:** out-rally the CPU. Your total number of match wins is saved
  and shown on the menu card.

### 5. Minesweeper

Use the numbers to work out where the mines are hidden. A number tells you
how many mines touch that square. Reveal every safe square to win; reveal
a mine and the game ends.

- **Difficulties:** Easy (9×9, 10 mines), Medium (16×16, 40 mines), and
  Hard (30×16, 99 mines).
- **Controls:** left-click (or tap) to reveal a square, right-click or
  long-press to place/remove a flag. Clicking a revealed number whose
  neighbouring flags match the number "chords" — it reveals all remaining
  neighbours at once. The smiley-face button starts a new game.
- **Features:** your first click is always safe (mines are placed
  afterwards, away from that square), empty areas flood-open on their own,
  and the timer plus a best time per difficulty are kept in the header.
- **Goal:** clear the whole field as fast as you can.

## How it was made

Everything in this project — the games and this README — was made by
**SlipCode**, an AI coding agent that works directly in this repository.

1. A SlipCode run was given the prompt: *"make a file which when opened
   shows a menu of 5 games which you can play. they should be classic
   games."* SlipCode inspected the repository, chose five classics
   (Snake, Tetris, Breakout, Pong and Minesweeper), and created
   [`games.html`](games.html) — a single self-contained file of about
   2,100 lines — which was committed back to the repository as
   "Apply SlipCode changes".
2. A follow-up SlipCode run was then given the prompt *"create a readme
   describing the 5 games and how it was all made by slipcode"*, which
   produced this README.

### Technical notes

- **One file, no dependencies:** plain HTML, CSS and JavaScript in
  `games.html`. No frameworks, libraries, fonts, images, build step or
  server — it runs entirely offline, straight from the file system.
- **Rendering:** the Canvas 2D API draws Snake, Tetris, Breakout and Pong;
  Minesweeper uses a DOM grid of buttons, which suits clicking, right-click
  flags and long-press touch input.
- **Structure:** a small shared "app shell" shows and hides the menu and
  game screens, runs one `requestAnimationFrame` loop, and tracks pressed
  keys. Each game registers itself with `start` / `stop` / `tick` /
  `onKeyDown` handlers, so the five games are independent modules inside
  the one file.
- **Touch & pause:** touch controls appear automatically on coarse-pointer
  devices, and games auto-pause when the tab loses focus or is hidden.
- **Persistence:** best scores, Pong wins, Minesweeper best times and your
  chosen Minesweeper difficulty are stored in `localStorage` under the
  `classic-arcade:` key prefix.

## Files

| File         | Description                                            |
|--------------|--------------------------------------------------------|
| `games.html` | The complete Classic Arcade — menu plus all five games |
| `README.md`  | This document                                          |
