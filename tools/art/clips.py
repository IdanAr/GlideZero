"""Makes every move of the riders: tools/art/run.sh clips [hb_rig|street_rig] [move]

Each move is a few poses with the time between them filled in. A pose says where the hips,
the board, the feet and the arms are, and the legs are bent to fit. The game itself turns the
whole rider for spins and flips, so a trick here only adds what the body and the board do.

Places and directions are (forward, toe side, up), with the board pointing forward and the
rider's left shoulder too. Angles are in degrees:
  yaw    the chest turns towards the front
  bend   the chest goes down over the toes; for the board, the toe edge goes down
  tilt   leans back; for the board, the nose goes up
"""
import math
import os
import sys
from pathlib import Path

import bpy
from mathutils import Matrix, Quaternion, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import fit_outfit  # noqa: E402
import manifest  # noqa: E402
import street  # noqa: E402

FPS = 30
FORWARD, TOES, UP = Vector((0, -1, 0)), Vector((-1, 0, 0)), Vector((0, 0, 1))
# The skeleton stands facing the front, and a rider stands sideways.
SIDEWAYS = Quaternion(UP, math.radians(-90))
MIDDLE = 0.6  # metres above the deck that a rider rolls around

RIDE = dict(
    hips=(0, -0.06, 0.74), yaw=14, bend=24, tilt=0,       # hips: the height is a share of standing
    chest_yaw=16, chest_bend=8, chest_tilt=0,
    look=62, look_bend=4,                                 # where the face points, by itself
    left=(0.85, 0.15, -0.30), left_fore=(0.80, 0.40, 0.10),
    right=(-0.85, 0.05, -0.30), right_fore=(-0.75, 0.45, 0.12),
    foot_left=(0.34, -0.09, 0, 18), foot_right=(-0.34, -0.09, 0, -8),  # on the board, and yaw
    toes_down=0, loose=0,                                 # loose: the feet don't turn with the board
    board=(0, 0, 0), board_tilt=0, board_bend=0, board_yaw=0,
    roll=0, somersault=0,                                 # rider and board together
    curl=0,                                               # how far the fingers are bent
)


def pose(base=RIDE, **changes):
    unknown = set(changes) - set(base)
    if unknown:
        raise KeyError(f"no such part of a pose: {unknown}")
    return {**base, **changes}


CROUCH = pose(hips=(0, -0.12, 0.52), bend=42, chest_bend=14, look_bend=0,
              left=(0.70, 0.30, -0.60), left_fore=(0.70, 0.60, -0.10),
              right=(-0.85, -0.10, -0.20), right_fore=(-0.90, 0.10, 0.25))
BOOST = pose(hips=(0.10, -0.08, 0.56), yaw=34, bend=44, chest_yaw=24, chest_bend=12, look=78, look_bend=-6,
             left=(0.40, 0.55, -0.70), left_fore=(0.95, 0.10, 0.05),
             right=(-0.90, -0.25, 0.05), right_fore=(-0.95, -0.15, 0.20))
BRAKE = pose(hips=(-0.12, -0.26, 0.60), yaw=30, bend=30, look=60, board_yaw=42, board_bend=-11,
             left=(0.75, 0.35, 0.15), left_fore=(0.70, 0.40, 0.55),
             right=(-0.65, 0.40, 0.10), right_fore=(-0.50, 0.65, 0.50))
LEAN_RIGHT = pose(hips=(0, 0.15, 0.62), bend=40, chest_bend=16, board_bend=15,
                  left=(0.80, 0.45, -0.45), left_fore=(0.60, 0.80, -0.20),
                  right=(-0.85, -0.15, 0.30), right_fore=(-0.80, -0.05, 0.60))
LEAN_LEFT = pose(hips=(0, -0.44, 0.52), bend=8, chest_bend=10, board_bend=-15,
                 left=(0.75, 0.55, 0.10), left_fore=(0.60, 0.75, 0.25),
                 right=(-0.75, -0.45, -0.35), right_fore=(-0.80, -0.50, 0.10))
AIR = pose(hips=(0, -0.10, 0.70), bend=30, board=(0, 0, 0.08), board_tilt=6,
           left=(0.85, 0.10, 0.25), left_fore=(0.75, 0.15, 0.55),
           right=(-0.85, 0.05, 0.25), right_fore=(-0.70, 0.10, 0.60))
TUCK = pose(AIR, hips=(0, -0.10, 0.70), bend=62, chest_bend=30, look_bend=24, board=(0, 0, 0.30), board_tilt=0,
            left=(0.55, 0.60, -0.60), left_fore=(-0.10, 0.50, -0.85),
            right=(-0.55, 0.60, -0.60), right_fore=(0.10, 0.50, -0.85))
WIDE = pose(AIR, hips=(0, -0.05, 0.82), bend=10, chest_bend=-6,
            left=(0.95, 0, 0.30), left_fore=(0.95, 0, 0.30),
            right=(-0.95, 0, 0.30), right_fore=(-0.95, 0, 0.30))


def swing(turns, *poses):
    """A loop that goes through the poses and back to the first, this many times."""
    def at(time):
        place = (time * turns % 1) * len(poses)
        index = int(place) % len(poses)
        return mixed(poses[index], poses[(index + 1) % len(poses)], eased(place % 1))
    return at


def keys(*timed):
    """Goes from pose to pose, each given with its time from 0 to 1."""
    def at(time):
        for (start, one), (end, other) in zip(timed, timed[1:]):
            if time <= end:
                return mixed(one, other, eased((time - start) / (end - start)))
        return timed[-1][1]
    return at


def straight(times, **turning):
    """Adds a turn at an even pace between two times to what the poses do."""
    start, end = times

    def wrap(at):
        def turned(time):
            share = min(max((time - start) / (end - start), 0), 1)
            result = dict(at(time))
            for part, angle in turning.items():
                result[part] += angle * share
            return result
        return turned
    return wrap


def eased(x):
    return x * x * (3 - 2 * x)


def mixed(one, other, share):
    def between(a, b):
        return tuple(map(between, a, b)) if isinstance(a, tuple) else a + (b - a) * share
    return {part: between(one[part], other[part]) for part in one}


def nudged(base, **by):
    def add(a, b):
        return tuple(map(add, a, b)) if isinstance(a, tuple) else a + b
    return pose(base, **{part: add(base[part], amount) for part, amount in by.items()})


def breathing(base, deep=0.025):
    """The small bob that every riding pose shares, so that they blend without a jump."""
    return swing(2, base, nudged(base, hips=(0, 0, -deep), chest_bend=2,
                                 left_fore=(0, 0, 0.08), right_fore=(0, 0, 0.08)))


KICK = pose(AIR, hips=(0, -0.08, 0.86), bend=26, loose=1, board=(0, 0, -0.12), board_tilt=0,
            foot_left=(0.30, -0.09, 0.42, 18), foot_right=(-0.30, -0.09, 0.42, -8))
WHIP = pose(KICK, hips=(0, -0.05, 0.90), bend=16, foot_left=(0.16, -0.05, 0.45, 18), foot_right=(-0.16, -0.05, 0.45, -8),
            left=(0.80, 0.10, 0.55), left_fore=(0.60, 0.10, 0.80),
            right=(-0.80, 0.10, 0.55), right_fore=(-0.60, 0.10, 0.80))
GRAB = pose(AIR, hips=(0, -0.16, 0.66), bend=52, chest_yaw=-4, chest_bend=24, board=(0, 0.04, 0.32), board_bend=-14,
            left=(0.70, -0.20, 0.70), left_fore=(0.40, -0.15, 0.95),
            right=(-0.10, 0.45, -0.90), right_fore=(0.10, 0.10, -1.0))
SPIN = pose(TUCK, bend=34, chest_bend=12, chest_yaw=34, look=95, look_bend=0, board=(0, 0, 0.18),
            left=(0.10, 0.85, -0.10), left_fore=(-0.85, 0.40, 0.05),
            right=(0.10, 0.85, -0.25), right_fore=(0.85, 0.40, -0.05))
SUPERMAN = pose(AIR, hips=(-0.30, 0, 1.12), yaw=88, bend=88, chest_yaw=0, chest_bend=-12, look=90, look_bend=-4,
                loose=1, board=(0.50, 0, 0.42), board_tilt=0, toes_down=60,
                foot_left=(-1.50, -0.16, 0.42, 90), foot_right=(-1.50, 0.16, 0.42, 90),
                left=(0.65, -0.30, -0.70), left_fore=(0.30, 0.05, -0.95),
                right=(0.65, 0.30, -0.70), right_fore=(0.30, -0.05, -0.95))
CORKSCREW = pose(TUCK, bend=40, chest_bend=16, chest_yaw=26, look=80, board=(0, 0, 0.16),
                 left=(0.60, 0.30, 0.75), left_fore=(0.20, 0.20, 0.95),
                 right=(-0.40, 0.60, -0.60), right_fore=(0.40, 0.70, -0.50))
FLAIL = pose(hips=(0, 0.05, 0.80), yaw=30, bend=4, chest_bend=-14, chest_yaw=0, look=40, look_bend=-16, loose=1,
             left=(0.80, 0.10, 0.65), left_fore=(0.40, 0.30, 0.95),
             right=(-0.80, 0.10, -0.10), right_fore=(-0.85, 0.40, -0.40),
             foot_left=(0.42, 0.10, 0.20, 30), foot_right=(-0.42, -0.24, 0.02, -20),
             board=(0.10, 0.06, -0.14), board_tilt=14, board_bend=12, board_yaw=18)
FLAIL_BACK = pose(FLAIL, bend=20, chest_bend=6, left=(0.80, 0.10, -0.10), left_fore=(0.85, 0.40, -0.40),
                  right=(-0.80, 0.10, 0.65), right_fore=(-0.40, 0.30, 0.95),
                  foot_left=(0.42, -0.20, 0.02, 10), foot_right=(-0.42, 0.10, 0.22, -30),
                  board_tilt=-14, board_bend=-14, board_yaw=-18)
DIZZY = pose(hips=(0, -0.12, 0.60), bend=26, chest_yaw=30, look=70,
             left=(0.70, 0.60, 0.30), left_fore=(0.50, 0.60, 0.70),
             right=(-0.85, -0.30, 0.30), right_fore=(-0.70, -0.40, 0.65))
CHEER = pose(hips=(0, -0.02, 0.90), yaw=26, bend=4, chest_bend=-6, look=40, look_bend=-10,
             left=(0.50, 0.10, 0.90), left_fore=(0.20, 0.10, 1.0),
             right=(-0.50, 0.10, 0.90), right_fore=(-0.20, 0.10, 1.0))
IDLE = pose(hips=(-0.05, -0.02, 0.92), yaw=20, bend=6, chest_bend=2, look=40, look_bend=0,
            left=(0.35, 0.10, -0.95), left_fore=(0.15, 0.55, -0.80),
            right=(-0.35, 0.05, -0.95), right_fore=(-0.15, 0.50, -0.85))

# Each move's length in seconds, though the game stretches a trick over the time it takes.
MOVES = {
    "ride": (2, breathing(RIDE)),
    "crouch": (1, keys((0, RIDE), (1, CROUCH))),
    "boost": (2, breathing(BOOST, 0.035)),
    "brake": (2, breathing(BRAKE)),
    "lean-left": (2, breathing(LEAN_LEFT)),
    "lean-right": (2, breathing(LEAN_RIGHT)),
    "air": (1, swing(1, AIR, nudged(AIR, left=(0, 0, 0.25), right=(0, 0, 0.25), hips=(0, 0, -0.03)))),
    "grab": (1, keys((0, AIR), (0.35, GRAB), (0.7, GRAB), (1, AIR))),
    "spin": (1, keys((0, AIR), (0.2, SPIN), (0.75, SPIN), (1, AIR))),
    "kickflip": (1, straight((0.15, 0.8), board_bend=360)(
        keys((0, AIR), (0.2, KICK), (0.75, KICK), (1, AIR)))),
    "tailwhip": (1, straight((0.12, 0.85), board_yaw=360)(
        keys((0, AIR), (0.2, WHIP), (0.78, WHIP), (1, AIR)))),
    "backflip": (1, keys((0, AIR), (0.18, WIDE), (0.45, TUCK), (0.7, TUCK), (1, AIR))),
    "superman": (1, keys((0, AIR), (0.32, SUPERMAN), (0.72, SUPERMAN), (1, AIR))),
    "corkscrew": (1, straight((0.05, 0.95), roll=360)(
        keys((0, AIR), (0.25, CORKSCREW), (0.75, CORKSCREW), (1, AIR)))),
    "double-back": (1, straight((0.05, 0.95), somersault=360)(
        keys((0, AIR), (0.2, TUCK), (0.8, TUCK), (1, AIR)))),
    "wobble": (0.5, swing(1, nudged(DIZZY, chest_tilt=12, board_bend=8, left=(0, 0, 0.5), right=(0, 0, -0.5)),
                          nudged(DIZZY, chest_tilt=-12, board_bend=-8, left=(0, 0, -0.5), right=(0, 0, 0.5)))),
    "spin-out": (0.5, swing(1, DIZZY, nudged(DIZZY, hips=(0.05, 0.03, -0.04), chest_tilt=10, look_bend=12))),
    "crash": (0.4, swing(1, FLAIL, FLAIL_BACK)),
    "cheer": (1, swing(2, CHEER, nudged(CHEER, hips=(0, 0, -0.14), left_fore=(0.5, 0, -0.3), right_fore=(-0.5, 0, -0.3)))),
    "menu-idle": (4, swing(1, IDLE, nudged(IDLE, hips=(0.10, 0, -0.02), chest_bend=3, look=14, tilt=-3))),
}


# --- The street riders: lower and wider than the first ones, with the hits and drifts of the street rules.

S_RIDE = pose(hips=(0, -0.10, 0.62), yaw=18, bend=34, chest_yaw=18, chest_bend=10, look=68, look_bend=-4,
              left=(0.80, 0.25, -0.55), left_fore=(0.80, 0.45, -0.05),
              right=(-0.85, -0.05, -0.50), right_fore=(-0.80, 0.35, 0.05),
              foot_left=(0.42, -0.09, 0, 24), foot_right=(-0.42, -0.09, 0, -6))
S_CROUCH = pose(S_RIDE, hips=(0, -0.14, 0.44), bend=52, chest_bend=16, look_bend=-8,
                left=(0.60, 0.40, -0.75), left_fore=(0.70, 0.60, -0.30),
                right=(-0.85, -0.30, -0.10), right_fore=(-0.90, -0.20, 0.30))
S_BOOST = pose(S_RIDE, hips=(0.14, -0.10, 0.48), yaw=38, bend=52, chest_yaw=26, chest_bend=12, look=84, look_bend=-14,
               left=(0.35, 0.55, -0.80), left_fore=(0.90, 0.30, -0.20),
               right=(-0.90, -0.35, 0.00), right_fore=(-0.95, -0.25, 0.15))
S_BRAKE = pose(S_RIDE, hips=(-0.14, -0.30, 0.52), yaw=30, bend=30, look=62, board_yaw=48, board_bend=-14,
               left=(0.75, 0.40, 0.05), left_fore=(0.75, 0.40, 0.40),
               right=(-0.65, 0.20, -0.20), right_fore=(-0.65, 0.55, 0.20))
S_LEAN_RIGHT = pose(S_RIDE, hips=(0, 0.20, 0.50), bend=52, chest_bend=18, board_bend=18,
                    left=(0.80, 0.35, -0.50), left_fore=(0.75, 0.65, -0.35),
                    right=(-0.75, -0.40, 0.30), right_fore=(-0.80, -0.30, 0.50))
S_LEAN_LEFT = pose(S_RIDE, hips=(0, -0.46, 0.44), bend=14, chest_bend=14, board_bend=-18,
                   left=(0.75, 0.60, 0.05), left_fore=(0.65, 0.75, 0.20),
                   right=(-0.70, -0.45, -0.55), right_fore=(-0.80, -0.50, -0.20))
# A hand almost on the road, on the side of the turn, and the other arm out for balance.
DRIFT_RIGHT = pose(S_RIDE, hips=(-0.06, 0.34, 0.28), yaw=20, bend=74, chest_yaw=12, chest_bend=24, look=62, look_bend=-34,
                   board_bend=26, board_tilt=3,
                   left=(0.40, 0.40, -0.95), left_fore=(0.30, 0.25, -1.0),
                   right=(-0.80, -0.40, 0.60), right_fore=(-0.85, -0.25, 0.65))
DRIFT_LEFT = pose(S_RIDE, hips=(-0.06, -0.62, 0.20), yaw=26, bend=-14, chest_yaw=8, chest_bend=6, look=72, look_bend=0,
                  board_bend=-26, board_tilt=3,
                  left=(0.80, 0.55, 0.40), left_fore=(0.75, 0.55, 0.50),
                  right=(-0.40, -0.45, -0.95), right_fore=(-0.25, -0.35, -1.0))
STAGGER_RIGHT = pose(S_RIDE, hips=(-0.04, 0.36, 0.60), yaw=6, bend=62, chest_yaw=-12, chest_bend=32, look=30, look_bend=14,
                     board_bend=24, board_yaw=16, loose=0.5,
                     left=(0.75, 0.70, -0.35), left_fore=(0.45, 0.95, 0.10),
                     right=(-0.85, -0.35, 0.65), right_fore=(-0.60, -0.10, 0.95), foot_right=(-0.44, -0.24, 0.20, -6))
STAGGER_LEFT = pose(S_RIDE, hips=(-0.08, -0.48, 0.58), yaw=26, bend=-28, chest_yaw=22, chest_bend=-12, look=44, look_bend=4,
                    board_bend=-24, board_yaw=-16, loose=0.5,
                    left=(0.85, 0.50, 0.55), left_fore=(0.55, 0.85, 0.75),
                    right=(-0.75, -0.65, -0.30), right_fore=(-0.80, -0.50, 0.35), foot_left=(0.44, 0.06, 0.22, 24))
# Thrown forward off the feet, down on the shoulder, over once, then flat on the road beside the board.
THROWN = pose(S_RIDE, hips=(0.25, 0.10, 0.72), yaw=70, bend=62, chest_yaw=6, chest_bend=20, look=80, look_bend=10, loose=1,
              left=(0.80, -0.30, 0.10), left_fore=(0.90, -0.10, -0.30),
              right=(0.70, 0.45, 0.10), right_fore=(0.90, 0.25, -0.30),
              foot_left=(-0.40, -0.25, 0.42, 70), foot_right=(-0.70, 0.15, 0.62, 80), toes_down=50,
              board=(-0.10, -0.10, 0.02), board_tilt=-16, board_yaw=30)
LANDED = pose(THROWN, hips=(0.55, 0.12, 0.16), yaw=80, bend=86, chest_yaw=10, chest_bend=6, look=86, look_bend=-16,
              left=(0.85, -0.45, -0.05), left_fore=(0.95, 0.10, -0.10),
              right=(0.75, 0.55, -0.05), right_fore=(0.95, 0.10, -0.10),
              foot_left=(-0.38, -0.12, 0.10, 80), foot_right=(-0.52, 0.34, -0.10, 96), toes_down=70,
              board=(-0.35, -0.80, -0.10), board_tilt=0, board_bend=-24, board_yaw=48)
DOWN = pose(LANDED, hips=(0.45, 0.10, -0.08), look_bend=-6)
PUSH_UP = pose(S_RIDE, hips=(0.10, 0.02, 0.34), yaw=62, bend=58, chest_yaw=8, chest_bend=10, look=80, look_bend=-22, loose=0.6,
               left=(0.35, -0.25, -0.95), left_fore=(0.30, 0.00, -1.0),
               right=(0.20, 0.40, -0.95), right_fore=(0.25, 0.10, -1.0),
               foot_left=(0.28, -0.16, 0, 40), foot_right=(-0.42, 0.02, 0, 40), toes_down=8, board_yaw=16)
SHOVE_RIGHT = pose(S_RIDE, hips=(0, 0.26, 0.60), yaw=2, bend=30, chest_yaw=-6, chest_bend=14, look=16, look_bend=0, board_bend=14,
                   left=(0.40, 0.95, 0.05), left_fore=(0.15, 1.0, 0.10),
                   right=(-0.40, 0.95, 0.05), right_fore=(-0.15, 1.0, 0.10))
# Heel side: the shoulder and the elbow go into them.
SHOVE_LEFT = pose(S_RIDE, hips=(0, -0.42, 0.58), yaw=44, bend=-10, chest_yaw=30, chest_bend=4, look=110, look_bend=4, board_bend=-14,
                  left=(0.25, -0.75, 0.20), left_fore=(0.55, 0.40, 0.55),
                  right=(-0.45, -0.90, 0.05), right_fore=(-0.10, -0.95, 0.15))

# Beside the board, not on it: yaw 90 faces the front. The feet go where the board is, so it stays
# under them here. The game puts it at the right side, and the right hand on its edge.
STAND = pose(hips=(-0.02, 0, 0.985), yaw=90, bend=0, tilt=-4, chest_yaw=9, chest_bend=-2, chest_tilt=6,
             look=97, look_bend=-1,
             left=(-0.22, -0.40, -0.90), left_fore=(0.28, -0.18, -0.94),
             right=(-0.30, 0.42, -0.86), right_fore=(0.42, 0.30, -0.85),
             foot_left=(0.07, -0.23, 0, 106), foot_right=(-0.07, 0.13, 0, 84), curl=28)


def at_ease(base, breaths=2):
    """A loop of slow breaths, with the weight going from one leg to the other once."""
    def at(time):
        sway, breath = math.sin(time * math.tau), (1 - math.cos(time * math.tau * breaths)) / 2
        return nudged(base, hips=(0, 0.014 * sway, -0.003 * abs(sway) ** 2), tilt=1.2 * sway, chest_tilt=-1.6 * sway,
                      chest_bend=-1.8 * breath, look=3.0 * sway, look_bend=0.8 * breath,
                      left=(0, -0.02 * breath, 0), left_fore=(0.02 * breath, -0.02 * breath, 0))
    return at


STREET_MOVES = {
    **MOVES,
    "ride": (2, breathing(S_RIDE)),
    "crouch": (1, keys((0, S_RIDE), (1, S_CROUCH))),
    "boost": (2, breathing(S_BOOST, 0.035)),
    "brake": (2, breathing(S_BRAKE)),
    "lean-left": (2, breathing(S_LEAN_LEFT)),
    "lean-right": (2, breathing(S_LEAN_RIGHT)),
    "drift-left": (1, breathing(DRIFT_LEFT, 0.012)),
    "drift-right": (1, breathing(DRIFT_RIGHT, 0.012)),
    "stumble-left": (0.4, keys((0, S_RIDE), (0.25, STAGGER_LEFT), (0.55, STAGGER_LEFT), (1, S_RIDE))),
    "stumble-right": (0.4, keys((0, S_RIDE), (0.25, STAGGER_RIGHT), (0.55, STAGGER_RIGHT), (1, S_RIDE))),
    "fall": (0.6, keys((0, STAGGER_RIGHT), (0.3, THROWN), (0.62, LANDED), (1, DOWN))),
    "get-up": (0.45, keys((0, DOWN), (0.5, PUSH_UP), (1, S_RIDE))),
    "shove-left": (0.35, keys((0, S_RIDE), (0.3, SHOVE_LEFT), (0.5, SHOVE_LEFT), (1, S_RIDE))),
    "shove-right": (0.35, keys((0, S_RIDE), (0.3, SHOVE_RIGHT), (0.5, SHOVE_RIGHT), (1, S_RIDE))),
    "stand": (6, at_ease(STAND)),
}


class Body:
    """Turns a pose into where every bone is."""

    def __init__(self, rig):
        self.rig = rig
        self.rest = {bone.name.split(":")[-1]: bone.matrix_local.copy() for bone in rig.data.bones}
        self.parent = {bone.name.split(":")[-1]: bone.parent.name.split(":")[-1] if bone.parent else None
                       for bone in rig.data.bones}
        self.full = {bone.name.split(":")[-1]: bone.name for bone in rig.data.bones}
        self.order = [bone.name.split(":")[-1] for bone in rig.data.bones]  # parents come first

    def head(self, bone):
        return self.rest[bone].translation

    def bones(self, p):
        """Each bone's place, on the way out from the hips."""
        whole = (Matrix.Translation(UP * MIDDLE) @ (around(FORWARD, p["roll"]) @ around(TOES, p["somersault"])).to_matrix().to_4x4()
                 @ Matrix.Translation(-UP * MIDDLE))
        turn = whole.to_quaternion()
        board_turn = turn @ around(UP, p["board_yaw"]) @ around(FORWARD, p["board_bend"]) @ around(TOES, p["board_tilt"])
        board_place = whole @ place(p["board"])

        hips_turn = turn @ around(UP, p["yaw"]) @ around(FORWARD, p["bend"]) @ around(TOES, p["tilt"])
        forward, toes, height = p["hips"]
        hips = whole @ place((forward, toes, height * self.head("Hips").z))
        chest_turn = hips_turn @ around(UP, p["chest_yaw"]) @ around(FORWARD, p["chest_bend"]) @ around(TOES, p["chest_tilt"])
        look = turn @ around(UP, p["look"]) @ around(FORWARD, p["look_bend"])

        done = {}
        for bone in self.order:
            above = self.parent[bone]
            carried = done[above] @ self.rest[above].inverted() @ self.rest[bone] if above else self.rest[bone]
            spin = carried.to_quaternion()
            at = carried.translation
            if bone == "Board":
                at, spin = board_place, board_turn @ self.rest[bone].to_quaternion()
            elif bone == "Hips":
                at, spin = hips, hips_turn @ SIDEWAYS @ self.rest[bone].to_quaternion()
            elif bone in ("Spine", "Spine1", "Spine2"):
                share = {"Spine": 0.33, "Spine1": 0.67, "Spine2": 1}[bone]
                spin = hips_turn.slerp(chest_turn, share) @ SIDEWAYS @ self.rest[bone].to_quaternion()
            elif bone in ("Neck", "Head"):
                spin = chest_turn.slerp(look, {"Neck": 0.4, "Head": 1}[bone]) @ SIDEWAYS @ self.rest[bone].to_quaternion()
            elif bone[4:] in ("Arm", "ForeArm") or bone[5:] in ("Arm", "ForeArm"):
                side = "left" if bone.startswith("Left") else "right"
                goal = turn @ vector(p[side + ("_fore" if "Fore" in bone else "")]).normalized()
                hand = bone.replace("ForeArm", "Hand") if "Fore" in bone else bone.replace("Arm", "ForeArm")
                now = spin @ self.rest[bone].to_quaternion().inverted() @ (self.head(hand) - self.head(bone))
                spin = now.rotation_difference(goal) @ spin
            elif bone.endswith(("UpLeg", "Leg")):
                side = "Left" if bone.startswith("Left") else "Right"
                if bone.endswith("UpLeg"):
                    legs = self.leg(side, at, p, turn, board_turn, board_place, hips_turn)
                    done[side] = legs
                spin = done[side][0 if bone.endswith("UpLeg") else 1] @ self.rest[bone].to_quaternion()
            elif bone.endswith("Foot"):
                spin = done["Left" if bone.startswith("Left") else "Right"][2] @ self.rest[bone].to_quaternion()
            elif bone.endswith("HandMiddle4") and p["curl"]:
                # The thumb is at the front of a hanging hand, and the palm towards the body.
                inwards = -p["curl"] if bone.startswith("Left") else p["curl"]
                spin = spin @ self.rest[bone].to_quaternion().inverted() @ around(FORWARD, inwards) @ self.rest[bone].to_quaternion()
            done[bone] = Matrix.Translation(at) @ spin.to_matrix().to_4x4()
        return done

    def leg(self, side, hip, p, turn, board_turn, board_place, hips_turn):
        """How far the thigh, the shin and the foot turn from standing, for the sole to be in place."""
        forward, toes, up, yaw = p[f"foot_{side.lower()}"]
        ground = board_turn.slerp(turn, p["loose"])
        foot = ground @ around(UP, yaw) @ SIDEWAYS @ Quaternion((1, 0, 0), math.radians(p["toes_down"]))
        ankle = board_place + ground @ vector((forward, toes, up)) + foot @ (UP * self.head(side + "Foot").z)

        thigh = (self.head(side + "Leg") - self.head(side + "UpLeg"))
        shin = (self.head(side + "Foot") - self.head(side + "Leg"))
        way = ankle - hip
        far = min(max(way.length, abs(thigh.length - shin.length) + 0.01), thigh.length + shin.length - 0.002)
        out = 0.55 if side == "Left" else -0.55
        knee_way = hips_turn @ vector((out, 1, 0.1))
        knee_way = (knee_way - knee_way.project(way)).normalized()
        way.normalize()
        along = (thigh.length ** 2 - shin.length ** 2 + far ** 2) / (2 * far)
        knee = hip + way * along + knee_way * math.sqrt(max(thigh.length ** 2 - along ** 2, 0))
        return (turned(thigh, knee - hip, knee_way), turned(shin, hip + way * far - knee, knee_way), foot)

    def key(self, p, frame):
        done = self.bones(p)
        for bone in self.order:
            above = self.parent[bone]
            carried = done[above] @ self.rest[above].inverted() @ self.rest[bone] if above else self.rest[bone]
            posed = self.rig.pose.bones[self.full[bone]]
            posed.rotation_mode = "QUATERNION"
            basis = carried.inverted() @ done[bone]
            turn = basis.to_quaternion()
            if frame > 0:
                turn.make_compatible(posed.rotation_quaternion)
            posed.rotation_quaternion = turn
            posed.location = basis.translation
            posed.keyframe_insert("rotation_quaternion", frame=frame)
            posed.keyframe_insert("location", frame=frame)


def around(axis, degrees):
    return Quaternion(axis, math.radians(degrees))


def vector(place_of):
    forward, toes, up = place_of
    return FORWARD * forward + TOES * toes + UP * up


place = vector


def turned(rest, goal, knee_way):
    """The turn from a standing bone, whose knee points to the front, to where it goes."""
    def frame(down, front):
        down = down.normalized()
        side = down.cross(front).normalized()
        return Matrix((down, side.cross(down), side)).transposed()
    return (frame(goal, knee_way) @ frame(rest, FORWARD).inverted()).to_quaternion()


def first_skeleton(root):
    rig, skin = fit_outfit.load_base(root, manifest.entry(root, fit_outfit.BASE))
    bpy.data.objects.remove(skin)
    return rig


# Each skeleton's moves, and what the names of their files begin with.
RIGS = {fit_outfit.RIG: (first_skeleton, MOVES, "clip"), street.RIG: (street.skeleton, STREET_MOVES, "clip-street")}


def main(root, rig_name, only=None):
    folder = root / "game/Assets/GlideZero/Art/Riders"
    folder.mkdir(parents=True, exist_ok=True)
    skeleton, moves, start = RIGS[rig_name]
    if only:
        moves = {only: moves[only]}
    for name, (seconds, at) in moves.items():
        bpy.ops.wm.read_factory_settings(use_empty=True)
        rig = skeleton(root)
        scene = bpy.context.scene
        scene.render.fps = FPS
        body, last = Body(rig), round(seconds * FPS)
        scene.frame_start, scene.frame_end = 0, last
        for frame in range(last + 1):
            body.key(at(frame / last), frame)
        # Turned like the outfits are: see fit_outfit.export.
        rig.data.transform(Matrix.Rotation(math.pi, 4, "Z"))
        rig.select_set(True)
        bpy.context.view_layer.objects.active = rig
        bpy.ops.export_scene.fbx(
            filepath=str(folder / f"{start}-{name}.fbx"), use_selection=True, object_types={"ARMATURE"},
            apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", add_leaf_bones=False,
            use_armature_deform_only=False, bake_anim=True, bake_anim_use_all_actions=False,
            bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0)
    print(f"clips: {len(moves)} moves for {rig_name}")


if __name__ == "__main__":
    main(Path(os.environ["ART_ROOT"]), *sys.argv[sys.argv.index("--") + 1:])
