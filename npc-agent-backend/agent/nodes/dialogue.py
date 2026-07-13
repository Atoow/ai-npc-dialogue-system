"""dialogue - 用各 NPC 的人格 system prompt 生成具体对话。"""
import asyncio
from agent.state import AgentState
from llm.provider import get_provider
from llm.prompts import NPC_TALK_PROMPT, build_favorability_tone, NPC_PERSONAS
from models.npc_state import get_npc, update_favorability, update_relationship, log_event

MAX_DIALOGUE_ROUNDS = 8


def generate_dialogue(state: AgentState) -> AgentState:
    actor_name = state.get("actor")
    target_name = state.get("target")

    if not actor_name or not target_name or state.get("round_count", 0) >= MAX_DIALOGUE_ROUNDS:
        return state

    round_count = state.get("round_count", 0)
    actor = get_npc(actor_name)
    target = get_npc(target_name)
    topic = state.get("topic", "闲聊")
    persona = NPC_PERSONAS.get(actor_name, "")
    tone = build_favorability_tone(actor.favorability)

    if round_count == 0:
        prompt = NPC_TALK_PROMPT.format(
            persona=persona, emotion_tone=tone, target_name=target_name,
            topic=topic, last_said="（这是你们的第一次对话）",
            target_last_said="（还没说话）",
        )
        text = asyncio.run(_call_llm(prompt))
        actor.last_said = text
        log_event({"type": "dialogue", "speaker": actor_name, "text": text[:50]})
        return {**state, "dialogue_turns": [{"speaker": actor_name, "text": text}], "round_count": 1}

    return state


async def _call_llm(prompt: str) -> str:
    provider = get_provider()
    return await provider.generate([{"role": "user", "content": prompt}])
