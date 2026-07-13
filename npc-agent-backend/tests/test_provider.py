"""test_provider.py —— LLM Provider 测试（集成测试，需要 Ollama 运行）。"""
import pytest
import asyncio
from llm.provider import OllamaProvider, get_provider


@pytest.mark.asyncio
async def test_ollama_provider_returns_text():
    """OllamaProvider.generate 应返回非空字符串。"""
    p = OllamaProvider()
    result = await p.generate([{"role": "user", "content": "用一句话介绍自己"}])
    assert isinstance(result, str)
    assert len(result) > 0


@pytest.mark.asyncio
async def test_ollama_provider_handles_multi_turn():
    """OllamaProvider 能处理多轮对话。"""
    p = OllamaProvider()
    messages = [
        {"role": "system", "content": "你是一个简洁的助手，回复不超过5个字。"},
        {"role": "user", "content": "1+1等于几"},
    ]
    result = await p.generate(messages)
    assert isinstance(result, str)
    assert len(result) > 0


def test_get_provider_returns_same_instance():
    """get_provider 应返回全局单例。"""
    p1 = get_provider()
    p2 = get_provider()
    assert p1 is p2
    assert isinstance(p1, OllamaProvider)
