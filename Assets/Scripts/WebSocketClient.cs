using UnityEngine;
using System;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Concurrent;

/// <summary>
/// WebSocket 通信层 —— 连接后端 Agent，收发 JSON 指令。
/// 使用 .NET 内置 ClientWebSocket，无需外部依赖。
/// 挂载到场景中的 WebSocketManager 空物体上。
/// </summary>
public class WebSocketClient : MonoBehaviour
{
    public static WebSocketClient Instance;

    [Header("连接配置")]
    public string serverUrl = "ws://localhost:8765/ws";

    private ClientWebSocket _ws;
    private CancellationTokenSource _cts;
    private bool _connected = false;
    private readonly ConcurrentQueue<Action> _mainThreadActions = new ConcurrentQueue<Action>();

    public System.Action<NPCAction> OnActionReceived;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    async void Start()
    {
        await ConnectWithRetry(5);
    }

    async Task ConnectWithRetry(int maxRetries)
    {
        for (int i = 0; i < maxRetries; i++)
        {
            try
            {
                _cts = new CancellationTokenSource();
                _ws = new ClientWebSocket();
                await _ws.ConnectAsync(new Uri(serverUrl), _cts.Token);
                _connected = true;
                Debug.Log("[WS] Connected to Agent backend");

                // 启动接收循环
                _ = ReceiveLoop();
                return;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[WS] Connection attempt {i + 1}/{maxRetries} failed: {e.Message}");
                await Task.Delay(2000);
            }
        }
        Debug.LogError("[WS] Failed to connect after retries");
    }

    async Task ReceiveLoop()
    {
        var buffer = new byte[4096];
        var messageBuilder = new StringBuilder();

        try
        {
            while (_ws != null && _ws.State == WebSocketState.Open)
            {
                messageBuilder.Clear();
                WebSocketReceiveResult result;

                do
                {
                    result = await _ws.ReceiveAsync(new ArraySegment<byte>(buffer), _cts.Token);
                    messageBuilder.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
                }
                while (!result.EndOfMessage);

                if (result.MessageType == WebSocketMessageType.Text)
                {
                    string json = messageBuilder.ToString();
                    _mainThreadActions.Enqueue(() => ParseAndDispatch(json));
                }
                else if (result.MessageType == WebSocketMessageType.Close)
                {
                    Debug.LogWarning("[WS] Server closed connection");
                    break;
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e)
        {
            Debug.LogError($"[WS] Receive error: {e.Message}");
        }
        finally
        {
            _connected = false;
        }
    }

    void ParseAndDispatch(string json)
    {
        try
        {
            var action = JsonUtility.FromJson<NPCAction>(json);
            if (action != null && !string.IsNullOrEmpty(action.type))
                OnActionReceived?.Invoke(action);
        }
        catch (Exception e)
        {
 