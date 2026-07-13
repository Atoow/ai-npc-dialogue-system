"""AgentState - LangGraph 状态图中流转的数据结构。"""
from typing import TypedDict


class AgentState(TypedDict):
    npc_summaries: list[dict]
    highest_motivation: float
    should_act: bool
    motivated_npc: str | None
    actor: str | None
    target: str | None
    topic: str
    decision_reason: str
    actions: list[dict]
    dialogue_turns: list[dict]
    round_count: int
