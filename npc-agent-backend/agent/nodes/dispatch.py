"""dispatch_actions - 将决策翻译为 Unity 可执行的指令序列。"""
from agent.state import AgentState
from models.npc_state import get_npc, log_event, social_motivation_color, motivity_color
from config import INTERACTION_BOOST


def dispatch_actions(state: AgentState) -> AgentState:
    actor_name = state.get("actor")
    target_name = state.get("target")

    if not actor_name or not target_name:
        return {**state, "actions": []}

    actions = []
    actor = get_npc(actor_name)
    target = get_npc(target_name)

    if actor_name != target_name:
        actions.append({
            "type": "move",
            "npc": actor_name,
            "target": target_name,
            "target_position": list(target.position),
            "speed": 2.0,
        })

        actions.append({
            "type": "emote",
            "npc": actor_name,
            "color": social_motivation_color(actor.social_motivation),
            "reason": "很想聊天",
        })

        actions.append({
            "type": "emote",
            "npc": target_name,
            "color": motivity_color(target.favorability),
            "reason": "有人来找",
        })

    actor.is_talking = True
    actor.talking_with = target_name
    if actor_name != target_name:
        target.is_talking = True
        target.talking_with = actor_name

    actor.social_motivation = min(1.0, actor.social_motivation + INTERACTION_BOOST)
    target.social_motivation = min(1.0, target.social_motivation + INTERACTION_BOOST * 0.5)

    log_event({"type": "dispatch", "actor": actor_name, "target": target_name, "n_actions": len(actions)})

    return {**state, "actions": actions, "round_count": 0}
