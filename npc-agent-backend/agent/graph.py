"""LangGraph 状态图 —— 编译 Agent 社交推理流程。"""
from langgraph.graph import StateGraph, END
from agent.state import AgentState
from agent.nodes.evaluate import evaluate_mood
from agent.nodes.decide import decide_social
from agent.nodes.dispatch import dispatch_actions
from agent.nodes.dialogue import generate_dialogue


def route_after_evaluate(state: AgentState) -> str:
    return "decide" if state["should_act"] else "idle"


def route_after_decide(state: AgentState) -> str:
    return "dispatch" if state.get("actor") is not None else "idle"


def route_after_dialogue(state: AgentState) -> str:
    rounds = state.get("round_count", 0)
    return "done" if rounds >= 2 or rounds == 0 else "done"


def build_graph() -> StateGraph:
    builder = StateGraph(AgentState)

    builder.add_node("evaluate", evaluate_mood)
    builder.add_node("decide", decide_social)
    builder.add_node("dispatch", dispatch_actions)
    builder.add_node("dialogue", generate_dialogue)

    builder.set_entry_point("evaluate")

    builder.add_conditional_edges("evaluate", route_after_evaluate, {
        "decide": "decide",
        "idle": END,
    })

    builder.add_conditional_edges("decide", route_after_decide, {
        "dispatch": "dispatch",
        "idle": END,
    })

    builder.add_edge("dispatch", "dialogue")

    builder.add_conditional_edges("dialogue", route_after_dialogue, {
        "done": END,
    })

    return builder


_graph = None


def get_graph():
    global _graph
    if _graph is None:
        _graph = build_graph().compile()
    return _graph
