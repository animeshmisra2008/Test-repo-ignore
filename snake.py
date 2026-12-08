#!/usr/bin/env python3

import curses
import random

START_LENGTH = 4
BASE_DELAY = 120
MIN_DELAY = 45
DELAY_STEP = 3

UP = (-1, 0)
DOWN = (1, 0)
LEFT = (0, -1)
RIGHT = (0, 1)

DIRECTIONS = {
    curses.KEY_UP: UP,
    curses.KEY_DOWN: DOWN,
    curses.KEY_LEFT: LEFT,
    curses.KEY_RIGHT: RIGHT,
    ord("w"): UP,
    ord("W"): UP,
    ord("s"): DOWN,
    ord("S"): DOWN,
    ord("a"): LEFT,
    ord("A"): LEFT,
    ord("d"): RIGHT,
    ord("D"): RIGHT,
}


def spawn_food(height, width, snake):
    free = [
        (y, x)
        for y in range(1, height)
        for x in range(width)
        if (y, x) not in snake
    ]
    return random.choice(free) if free else None


def put(stdscr, y, x, char, attr=0):
    try:
        stdscr.addch(y, x, char, attr)
    except curses.error:
        pass


def draw(stdscr, snake, food, score, paused):
    stdscr.erase()
    height, width = stdscr.getmaxyx()
    status = f" score {score}  arrows/wasd move  p pause  q quit "
    stdscr.addnstr(0, 0, status.ljust(width), max(0, width - 1), curses.A_REVERSE)
    for y, x in snake[1:]:
        put(stdscr, y, x, "o")
    if snake:
        put(stdscr, snake[0][0], snake[0][1], "@", curses.A_BOLD)
    if food is not None:
        put(stdscr, food[0], food[1], "*")
    if paused:
        message = " PAUSED "
        put(stdscr, height // 2, max(0, (width - len(message)) // 2), message)
    stdscr.refresh()


def run(stdscr):
    try:
        curses.curs_set(0)
    except curses.error:
        pass
    stdscr.keypad(True)
    stdscr.nodelay(True)

    while True:
        height, width = stdscr.getmaxyx()
        if height < 8 or width < 24:
            stdscr.timeout(-1)
            stdscr.erase()
            stdscr.addnstr(0, 0, "terminal too small", max(0, width - 1))
            stdscr.refresh()
            stdscr.getch()
            return

        center_y, center_x = height // 2, width // 2
        snake = [(center_y, center_x - i) for i in range(START_LENGTH)]
        direction = RIGHT
        pending = RIGHT
        food = spawn_food(height, width, snake)
        score = 0
        delay = BASE_DELAY
        over = False

        while not over:
            draw(stdscr, snake, food, score, False)
            stdscr.timeout(delay)
            key = stdscr.getch()

            if key in (ord("q"), ord("Q")):
                return
            if key in (ord("p"), ord("P")):
                draw(stdscr, snake, food, score, True)
                stdscr.timeout(-1)
                while True:
                    key = stdscr.getch()
                    if key in (ord("p"), ord("P")):
                        break
                    if key in (ord("q"), ord("Q")):
                        return
                stdscr.timeout(delay)
                continue
            new_direction = DIRECTIONS.get(key)
            if new_direction is not None and new_direction != (-direction[0], -direction[1]):
                pending = new_direction

            direction = pending
            head = (snake[0][0] + direction[0], snake[0][1] + direction[1])

            if not (0 < head[0] < height and 0 <= head[1] < width):
                over = True
                break
            if head in snake[:-1]:
                over = True
                break

            snake.insert(0, head)
            if head == food:
                score += 1
                delay = max(MIN_DELAY, BASE_DELAY - score * DELAY_STEP)
                food = spawn_food(height, width, snake)
                if food is None:
                    over = True
                    break
            else:
                snake.pop()

        draw(stdscr, snake, food, score, False)
        stdscr.timeout(-1)
        message = f" Game over - score {score} - r restart, q quit "
        while True:
            height, width = stdscr.getmaxyx()
            stdscr.addnstr(
                height // 2,
                0,
                message.center(max(0, width - 1)),
                max(0, width - 1),
                curses.A_BOLD,
            )
            stdscr.refresh()
            key = stdscr.getch()
            if key in (ord("r"), ord("R")):
                break
            if key in (ord("q"), ord("Q")):
                return


def main():
    try:
        curses.wrapper(run)
    except KeyboardInterrupt:
        pass


if __name__ == "__main__":
    main()
