"""test_prompts.py —— Prompt 模板测试。"""
from llm.prompts import build_favorability_tone, NPC_PERSONAS, NPC_TALK_PROMPT


def test_build_favorability_tone_high():
    """好感度 >= 80 返回热情语气。"""
    result = build_favorability_tone(85)
    assert "热情" in result or "亲密" in result


def test_build_favorability_tone_medium():
    """好感度 50-79 返回中等语气。"""
    result = build_favorability_tone(60)
    assert "中等" in result or "友善" in result or "礼貌" in result


def test_build_favorability_tone_low():
    """好感度 < 50 返回冷淡语气。"""
    result = build_favorability_tone(20)
    assert "冷淡" in result or "疏远" in result or "话少" in result


def test_all_npcs_have_personas():
    """所有 3 个 NPC 都有人格 prompt。"""
    from config import NPC_NAMES
    for name in NPC_NAMES:
        assert name in NPC_PERSONAS, f"{name} 缺少人格 prompt"
        assert len(NPC_PERSONAS[name]) > 10


def test_npc_talk_prompt_formats():
    """NPC_TALK_PROMPT 格式化后应包含关键信息。"""
    result = NPC_TALK_PROMPT.format(
        persona="你是一个战士",
        emotion_tone="态度热情",
        target_name="法师",
        topic="战斗",
        last_said="今天天气不错",
        target_last_said="是啊",
    )
    assert "你是一个战士" in result
    assert "态度热情" in result
    assert "法师" in result
    assert "战斗" in result
