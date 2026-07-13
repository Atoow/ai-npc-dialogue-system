"""decide_social - 基于 NPC 状态决定社交行为（纯规则决策）。"""
import random
from agent.state import AgentState
from models.npc_state import get_npc, get_relationship, log_event
from config import NPC_NAMES


TOPICS = [
    "最近的冒险经历", "天气和季节变化", "生意和市场行情", "古老的传说",
    "武器和装备", "魔法和咒语", "镇上来了新冒险者", "今天的食物怎么样",
]


def decide_social(state: AgentState) -> AgentState:
    if not state["should_act"] or state["motivated_npc"] is None:
        return {**state, "actor": None, "target": None, "topic": "", "decision_reason": ""}

    actor_name = state["motivated_npc"]

    candidates = []
    for name in NPC_NAMES:
        if name == actor_name:
            continue
        other = get_npc(name)
        if not other.is_talking:
            rel = get_relationship(actor_name, name)
            candidates.append((name, rel))

    if not candidates:
        return {
            **state, "actor": actor_name, "target": actor_name,
            "topic": "自言自语", "decision_reason": "没有人可以聊天",
        }

    names = [c[0] for c in candidates]
    weights = [c[1] / 100.0 + 0.1 for c in candidates]
    target_name = random.choices(names, weights=weights, k=1)[0]

    topic = random.choice(TOPICS)
    log_event({"type": "social_decision", "actor": actor_name, "target": target_name, "topic": topic})

    return {**state, "actor": actor_name, "target": target_name, "topic": topic,
            "decision_reason": f"{actor_name}社交动机高，选择了{target_name}"}
