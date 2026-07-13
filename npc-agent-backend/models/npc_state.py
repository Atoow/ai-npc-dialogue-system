"""NPC 运行时状态管理 —— 好感度、位置、社交动机、关系网络。"""
from dataclasses import dataclass
import time
from config import NPC_NAMES, DEFAULT_FAVOR


@dataclass
class NPCState:
    name: str
    favorability: int = DEFAULT_FAVOR
    social_motivation: float = 0.5
    position: tuple[float, float, float] = (0, 0, 0)
    is_talking: bool = False
    talking_with: str | None = None
    last_said: str = ""
    color_hex: str = "#FFFFFF"

    def dict_summary(self) -> dict:
        return {
            "name": self.name,
            "favorability": self.favorability,
            "social_motivation": round(self.social_motivation, 3),
            "position": list(self.position),
            "is_talking": self.is_talking,
            "talking_with": self.talking_with,
        }


_npc_states: dict[str, NPCState] = {}
_relationships: dict[tuple[str, str], int] = {}
_events_log: list[dict] = []


def init_npc_states():
    global _npc_states, _relationships, _events_log
    # Use mutate-in-place to avoid stale references in importing modules
    new_states = {name: NPCState(name=name) for name in NPC_NAMES}
    _npc_states.clear()
    _npc_states.update(new_states)
    _relationships.clear()
    for a in NPC_NAMES:
        for b in NPC_NAMES:
            if a < b:
                _relationships[(a, b)] = 50
    _events_log.clear()


def get_npc(name: str) -> NPCState:
    return _npc_states[name]


def get_npc_states() -> dict:
    return {n: s.dict_summary() for n, s in _npc_states.items()}


def get_relationship(a: str, b: str) -> int:
    key = tuple(sorted([a, b]))
    return _relationships.get(key, 50)


def update_favorability(name: str, delta: int):
    s = _npc_states[name]
    s.favorability = max(0, min(100, s.favorability + delta))


def update_relationship(a: str, b: str, delta: int):
    key = tuple(sorted([a, b]))
    current = _relationships.get(key, 50)
    _relationships[key] = max(0, min(100, current + delta))


def log_event(event: dict):
    event["timestamp"] = time.time()
    _events_log.append(event)
    if len(_events_log) > 20:
        _events_log.pop(0)


def recent_events(n: int = 5) -> list[dict]:
    return _events_log[-n:]


def motivity_color(favor: int) -> str:
    """好感度 → 颜色映射。"""
    ratio = favor / 100.0
    if ratio < 0.3:
        return "#8B0000"
    elif ratio < 0.5:
        return "#CD853F"
    elif ratio < 0.7:
        return "#DAA520"
    else:
        return "#228B22"


def social_motivation_color(motiv: float) -> str:
    """社交动机 → 色