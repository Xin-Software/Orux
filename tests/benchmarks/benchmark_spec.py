"""Trial definitions shared by benchmark execution and offline reporting."""
from typing import NamedTuple


class Profile(NamedTuple):
    seed: int
    size: int
    repeats: int


MODELS = ("gpt-6-luna", "gpt-6-sol")
ARMS = ("direct", "review", "fresh", "persistent", "discovery", "sequential")
GYM_ARMS = (*ARMS, "managed")
FAMILIES = ("course_schedule", "shortest_path", "knights_knaves", "zebra_puzzles",
            "calendar_arithmetic", "rotten_oranges", "color_cube_rotation", "basic_arithmetic")
PROFILES = {
    "quick": Profile(seed=454, size=3, repeats=1),
    "full": Profile(seed=1454, size=25, repeats=1),
    "qualification": Profile(seed=2454, size=50, repeats=3),
}
