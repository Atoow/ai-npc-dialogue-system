"""evaluate_mood - 评估各 NPC 社交动机，决定谁应该发起社交行为。"""
import random
import models.npc_state as ns
from agent.state import AgentState
from config import SOLO_BOREDOM_RATE, SOCIAL_MOTIVATION_THRESHOLD, NPC_NAMES


def evaluate_mood(state: AgentState) -> AgentState:
    summaries = []
    highest = 0.0
    motivated = None

    for name in NPC_NAMES:
        npc = ns.get_npc(name)

        if not npc.is_talking:
            # 随机回升：模拟 NPC 过段时间又想找人聊天
            npc.social_motivation = npc.social_motivation - SOLO_BOREDOM_RATE + random.uniform(0, SOLO_BOREDOM_RATE * 1.5)

        can_act = not npc.is_talking and npc.social_motivation >= SOCIAL_MOTIVATION_THRESHOLD

        summaries.append({
            "name": name,
            "favorability": npc.favorability,
            "social_motivation": npc.social_motivation,
            "is_talking": npc.is_talking,
            "talking_with": npc.talking_with,
            "position": list(npc.position),
            "can_act": can_act,
        })

        if can_act and npc.social_motivation > highest:
            highest = npc.social_motivation
            motivated = name

    return {
        **state,
        "npc_summaries": summaries,
