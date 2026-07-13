"""test_agent_nodes.py - Agent state graph node tests."""
import pytest
from models.npc_state import init_npc_states, get_npc
from agent.state import AgentState


def _make_state(**overrides) -> AgentState:
    s: AgentState = {
        "npc_summaries": [],
        "highest_motivation": 0.0,
        "should_act": False,
        "motivated_npc": None,
        "actor": None,
        "target": None,
        "topic": "",
        "decision_reason": "",
        "actions": [],
        "dialogue_turns": [],
        "round_count": 0,
    }
    s.update(overrides)
    return s


# ===== evaluate =====

class TestEvaluateMood:
    def test_high_motivation_npc_is_selected(self):
        init_npc_states()
        get_npc("铁血战士").social_motivation = 0.9
        get_npc("神秘法师").social_motivation = 0.2
        get_npc("金老板").social_motivation = 0.5

        from agent.nodes.evaluate import evaluate_mood
        result = evaluate_mood(_make_state())

        assert result["highest_motivation"] == 0.9
        assert result["motivated_npc"] == "铁血战士"
        assert result["should_act"] is True

    def test_no_action_when_all_low_motivation(self):
        init_npc_states()
        get_npc("铁血战士").social_motivation = 0.2
        get_npc("神秘法师").social_motivation = 0.1
        get_npc("金老板").social_motivation = 0.3

        from agent.nodes.evaluate import evaluate_mood
        result = evaluate_mood(_make_state())

        assert result["should_act"] is False

    def test_talking_npc_is_excluded(self):
        init_npc_states()
        get_npc("铁血战士").social_motivation = 0.9
        get_npc("铁血战士").is_talking = True
        get_npc("神秘法师").social_motivation = 0.8

        from agent.nodes.evaluate import evaluate_mood
        result = evaluate_mood(_make_state())

        # 铁血战士在说话，神秘法师应该被选中
        assert result["motivated_npc"] == "神秘法师"


# ===== decide =====

class TestDecideSocial:
    def test_no_actor_when_should_not_act(self):
        init_npc_states()
        from agent.nodes.decide import decide_social
        result = decide_social(_make_state(should_act=False))
        assert result["actor"] is None

    def test_picks_target_from_candidates(self):
        init_npc_states()
        get_npc("铁血战士").social_motivation = 0.9
        get_npc("神秘法师").position = (8, 0, 6)

        from agent.nodes.decide import decide_social
        result = decide_social(_make_state(
            should_act=True,
            motivated_npc="铁血战士",
        ))

        assert result["actor"] == "铁血战士"
        assert result["target"] is not None
        assert result["target"] != "铁血战士"
        assert len(result["topic"]) > 0


# ===== dispatch =====

class TestDispatchActions:
    def test_generates_move_action(self):
        init_npc_states()
        get_npc("铁血战士").position = (0, 0, 0)
        get_npc("神秘法师").position = (8, 0, 6)

        from agent.nodes.dispatch import dispatch_actions
        result = dispatch_actions(_make_state(
            actor="铁血战士", target="神秘法师", topic="战斗", should_act=True,
        ))

        actions = result["actions"]
        assert len(actions) >= 2
        move_actions = [a for a in actions if a["type"] == "move"]
        assert len(move_actions) == 1
        assert move_actions[0]["npc"] == "铁血战士"

    def test_sets_talking_state(self):
        init_npc_states()
        from agent.nodes.dispatch import dispatch_actions
        dispatch_actions(_make_state(
            actor="铁血战士", target="神秘法师", topic="战斗", should_act=True,
        ))

        assert get_npc("铁血战士").is_talking is True
        assert get_npc("铁血战士").talking_with == "神秘法师"
        assert get_npc("神秘法师").is_talking is True

    def test_no_actions_when_no_actor(self):
        from agent.nodes.dispatch import dispatch_actions
        result = dispatch_actions(_make_state())
        assert result["actions"] == []


# ===== dialogue =====

class TestDialogue:
    def test_returns_turn_from_actor(self):
        init_npc_states()
        from agent.nodes.dialogue import generate_dialogue

        with pytest.MonkeyPatch.context() as mp:
            async def fake_generate(messages):
                return "今天没什么怪物可打，无聊得很。"

            import agent.nodes.dialogue as mod
            mp.setattr(mod, "_call_llm", fake_generate)

            result = generate_dialogue(_make_state(
                actor="铁血战士", target="神秘法师", topic="战斗",
                should_act=True, round_count=0,
            ))

        turns = result["dialogue_turns"]
        assert len(turns) >= 1
        assert turns[0]["speaker"] == "铁血战士"
        assert result["round_count"] == 1

    def test_skips_when_over_max_rounds(self):
        init_npc_states()
        from agent.nodes.dialogue import generate_dialogue
        result = generate_dialogue(_make_state(
            actor="铁血战士", target="神秘法师", topic="战斗",
            round_count=10,
        ))
        assert len(result.get("dialogue_turns", []))