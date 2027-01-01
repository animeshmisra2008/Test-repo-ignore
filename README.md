# Classic Arcade — 11 Classic Games

Eleven timeless games in a single web page. Pick one from the menu and play —
no install, no build step, and no internet connection needed.

## How to play

Open [`games.html`](games.html) in any modern browser (for example by
double-clicking the file). You will see the **Classic Arcade** menu with
eleven game cards. Click a card to start that game, and use the **← Menu**
button at the top left — or press `Esc` — to return to the menu at any time.

Best scores and wins are saved automatically in your browser's
`localStorage`, so they are still shown on the menu cards next time you open
the page. Clearing your browser storage resets them.

## The eleven games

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

### 6. 2048

Slide the numbered tiles around the 4×4 board; when two tiles with the same
number collide they merge into one worth double. Merge your way up to the
elusive **2048** tile — and keep going for an even bigger score if you can.

- **Controls:** arrow keys or `W` `A` `S` `D` to slide, swipe on the board,
  or use the on-screen arrow buttons on touch screens. `R` restarts.
- **Features:** the game ends only when no slide can change the board, and
  making the 2048 tile prompts you to keep playing rather than ending the run.
- **Goal:** build bigger and bigger tiles without running out of room.

### 7. Space Invaders

Defend your ship at the bottom of the screen against a formation of aliens
that marches side to side and steadily descends. The fewer aliens remain,
the faster they move — and they shoot back.

- **Controls:** `←` / `→` or `A` / `D` to move (or drag with the mouse),
  `Space` to fire, `P` pause, `R` restart.
- **Features:** three lives with a brief invulnerability period after being
  hit, several formation levels that start lower and move faster, and alien
  bullets fired by the lowest invader in random columns.
- **Goal:** clear every formation without letting the aliens land.

### 8. Pac-Man

Eat every pellet in the maze to clear the level. The four ghosts — each with
its own personality — hunt you through the corridors, alternating between
chasing you and scattering to their corners. Eating a big power pellet turns
the tables: the ghosts turn blue and flee, and eating them scores bonus
points before they send you back to the start… er, send *them* back to their
house.

- **Controls:** arrow keys or `W` `A` `S` `D` to steer (you can queue a turn
  before reaching the junction, and reverse instantly), swipe on touch
  screens, `P` pause, `R` restart.
- **Features:** four ghosts with distinct targeting (direct pursuit, ambush
  ahead of you, flank using the leader's position, and shy approach),
  scatter/chase waves, frightened mode with flashing ghosts, chain bonuses
  for eating multiple ghosts on one power pellet, and faster levels after
  each cleared maze.
- **Goal:** clear the maze with all three lives to spare.

### 9. Flappy Bird

Tap to keep your bird airborne and thread the gaps in the passing pipes.
One mistake ends the run, so every point counts.

- **Controls:** `Space`, `↑` or `W`, click, or tap to flap; `P` pause,
  `R` restart.
- **Features:** the pipe gap narrows and the scroll speed rises as your
  score grows, the bird tilts with its climb and dive, and hitting a pipe
  sends it tumbling to the ground before the game-over screen appears.
- **Goal:** beat your best score one gap at a time.

### 10. Simon

The classic electronic memory game: Simon flashes coloured pads with tones
in an ever-growing sequence, and you must repeat it exactly from memory.
One wrong pad ends the game.

- **Controls:** click or tap the pads (or press `1`–`4`) to repeat the
  sequence, `R` to restart. Pads play back with rising speed each round.
- **Features:** Web Audio tones for each pad (created on your first
  interaction with the page), a distinctly low buzz on a mistake, and your
  best completed round saved.
- **Goal:** get as far into the sequence as you can remember.

### 11. Strike 3D

A first-person 3D shooter viewed through a raycast corridor arena. Hostile
war machines spawn in waves and path through the maze toward you, attacking
up close and firing glowing plasma bolts from a distance. Clear every wave
to advance; each wave brings more enemies and, from wave three, tougher
brutes.

- **Controls:** `W` `A` `S` `D` move and strafe, mouse look (click the arena
  to capture the pointer, or drag), `←` / `→` turn, click or `Space` fire
  (hold for automatic fire), `P` pause, `R` restart, `Esc` back to menu.
  On touch screens, on-screen buttons move, turn and fire, and dragging on
  the arena looks around.
- **Features:** a hand-built 24×25 grid maze rendered with a classic DDA
  raycaster using procedurally drawn wall textures, billboard enemy and
  pickup sprites clipped against a per-column depth buffer, and a live
  minimap; breadth-first "flow field" pathfinding that re-routes enemies as
  you move; health, ammo with slow regeneration and pickups dropped by
  enemies or found between waves; wave-clear bonuses, hit markers, weapon
  recoil, muzzle flashes and a damage vignette; Web Audio sound effects for
  shots, hits, pickups and waves.
- **Goal:** survive as many waves as you can and set a high score. Grunts
  are worth 100 points and brutes 250, plus a bonus for clearing each wave.

## How it was made

Everything in this project — the games and this README — was made by
**SlipCode**, an AI coding agent that works directly in this repository.

1. A SlipCode run was given the prompt: *"make a file which when opened
   shows a menu of 5 games which you can play. they should be classic
   games."* SlipCode inspected the repository, chose five classics
   (Snake, Tetris, Breakout, Pong and Minesweeper), and created
   [`games.html`](games.html) — a single self-contained file, originally
   about 2,100 lines — which was committed back to the repository as
   "Apply SlipCode changes".
2. A follow-up SlipCode run was then given the prompt *"create a readme
   describing the 5 games and how it was all made by slipcode"*, which
   produced this README.
3. A later SlipCode run was given the prompt *"add 5 more games"*, which
   extended the same single file with five more classics — 2048,
   Space Invaders, Pac-Man, Flappy Bird and Simon — using the same menu,
   saved-score and touch patterns, and updated this README to match.
4. A fourth SlipCode run was given the prompt *"add a first person 3d
   shooting game."* It added **Strike 3D**, a raycast first-person shooter
   that shares the same single-file shell, saved best score and touch
   controls, and updated this README plus the games guide to cover eleven
   games.

### Technical notes

- **One file, no dependencies:** plain HTML, CSS and JavaScript in
  `games.html`. No frameworks, libraries, fonts, images, build step or
  server — it runs entirely offline, straight from the file system.
- **Rendering:** the Canvas 2D API draws Snake, Tetris, Breakout, Pong,
  Space Invaders, Pac-Man, Flappy Bird and Strike 3D; Minesweeper, 2048 and
  Simon use DOM elements, which suit clicking, right-click flags, swipes
  and pads. Strike 3D is a software 3D renderer: a per-column DDA raycaster
  with procedural wall textures, depth-buffered billboard sprites, and a
  pre-rendered HUD, weapon and minimap on top.
- **Structure:** a small shared "app shell" shows and hides the menu and
  game screens, runs one `requestAnimationFrame` loop, and tracks pressed
  keys. Each game registers itself with `start` / `stop` / `tick` /
  `onKeyDown` handlers, so the eleven games are independent modules inside
  the one file.
- **Touch & pause:** touch controls appear automatically on coarse-pointer
  devices, and games auto-pause when the tab loses focus or is hidden.
- **Persistence:** best scores, Pong wins, Minesweeper best times and your
  chosen Minesweeper difficulty are stored in `localStorage` under the
  `classic-arcade:` key prefix.

## Files

| File              | Description                                               |
|-------------------|-----------------------------------------------------------|
| `games.html`      | The complete Classic Arcade — menu plus all eleven games  |
| `README.md`       | This document                                             |
| `games-readme.md` | A concise quick-reference guide to all eleven games       |
