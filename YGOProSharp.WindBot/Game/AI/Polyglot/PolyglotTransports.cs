using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace WindBot.Game.AI.Polyglot
{
    /// <summary>
    /// 零网络进程内委托 JSON-RPC 传输（适用于宿主内嵌 Python.NET / Jint / Wasmtime 以及确定性单元测试）。
    /// </summary>
    public sealed class InMemoryJsonRpcBotTransport : IJsonRpcBotTransport
    {
        private readonly Func<JsonObject, JsonObject> _objectHandler;
        private readonly Action _onDispose;
        private bool _disposed;

        public bool IsDisposed => _disposed;

        public InMemoryJsonRpcBotTransport(Func<JsonObject, JsonObject> handler, Action onDispose = null)
        {
            _objectHandler = handler ?? throw new ArgumentNullException(nameof(handler));
            _onDispose = onDispose;
        }

        public InMemoryJsonRpcBotTransport(Func<string, string> rawJsonHandler, Action onDispose = null)
        {
            ArgumentNullException.ThrowIfNull(rawJsonHandler);
            _objectHandler = req =>
            {
                string respText = rawJsonHandler(req.ToJsonString());
                if (string.IsNullOrWhiteSpace(respText))
                    return null;
                return JsonNode.Parse(respText) as JsonObject;
            };
            _onDispose = onDispose;
        }

        public JsonObject SendRequest(JsonObject request, int timeoutMilliseconds)
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(InMemoryJsonRpcBotTransport));

            return _objectHandler(request);
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            _onDispose?.Invoke();
        }
    }

    /// <summary>
    /// 基于 HTTP POST 的跨语言 JSON-RPC 2.0 传输（适用于 Python FastAPI/Flask、Node/Bun、Go、Rust 微服务）。
    /// </summary>
    public sealed class HttpJsonRpcBotTransport : IJsonRpcBotTransport
    {
        private const int MaxResponseBytes = 512 * 1024;
        private static readonly HttpClient SharedHttpClient = new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2)
        })
        {
            Timeout = Timeout.InfiniteTimeSpan
        };

        private readonly Uri _endpoint;
        private readonly HttpClient _customClient;
        private bool _disposed;

        public HttpJsonRpcBotTransport(Uri endpoint, HttpClient customClient = null)
        {
            _endpoint = endpoint ?? throw new ArgumentNullException(nameof(endpoint));
            if (_endpoint.Scheme != Uri.UriSchemeHttp && _endpoint.Scheme != Uri.UriSchemeHttps)
                throw new ArgumentException("HTTP JSON-RPC endpoint must use http:// or https:// scheme.", nameof(endpoint));

            _customClient = customClient;
        }

        public JsonObject SendRequest(JsonObject request, int timeoutMilliseconds)
        {
            if (_disposed)
                return null;

            HttpClient client = _customClient ?? SharedHttpClient;
            using CancellationTokenSource cts = new CancellationTokenSource(Math.Clamp(timeoutMilliseconds, 50, 15000));
            using HttpRequestMessage httpReq = new HttpRequestMessage(HttpMethod.Post, _endpoint)
            {
                Content = new StringContent(request.ToJsonString(), Encoding.UTF8, "application/json")
            };

            using HttpResponseMessage httpRes = client.Send(httpReq, HttpCompletionOption.ResponseHeadersRead, cts.Token);
            if (!httpRes.IsSuccessStatusCode)
                return null;

            using Stream respStream = httpRes.Content.ReadAsStream(cts.Token);
            string json = ReadBoundedUtf8(respStream, MaxResponseBytes);
            if (string.IsNullOrWhiteSpace(json))
                return null;

            return JsonNode.Parse(json) as JsonObject;
        }

        public void Dispose()
        {
            _disposed = true;
        }

        internal static string ReadBoundedUtf8(Stream stream, int maxBytes)
        {
            using MemoryStream ms = new MemoryStream();
            byte[] buffer = new byte[8192];
            int total = 0;
            while (true)
            {
                int read = stream.Read(buffer, 0, buffer.Length);
                if (read <= 0)
                    break;
                total += read;
                if (total > maxBytes)
                    throw new InvalidOperationException($"JSON-RPC response exceeded {maxBytes} bytes limit.");
                ms.Write(buffer, 0, read);
            }

            return Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length);
        }
    }

    /// <summary>
    /// 基于单对局长连接 WebSocket 的跨语言 JSON-RPC 2.0 传输。
    /// </summary>
    public sealed class WebSocketJsonRpcBotTransport : IJsonRpcBotTransport
    {
        private const int MaxFrameBytes = 512 * 1024;
        private readonly Uri _endpoint;
        private readonly object _sync = new object();
        private ClientWebSocket _socket;
        private bool _disposed;

        public WebSocketJsonRpcBotTransport(Uri endpoint)
        {
            _endpoint = endpoint ?? throw new ArgumentNullException(nameof(endpoint));
            string scheme = _endpoint.Scheme.ToLowerInvariant();
            if (scheme != "ws" && scheme != "wss")
                throw new ArgumentException("WebSocket JSON-RPC endpoint must use ws:// or wss:// scheme.", nameof(endpoint));
        }

        public JsonObject SendRequest(JsonObject request, int timeoutMilliseconds)
        {
            lock (_sync)
            {
                if (_disposed)
                    return null;

                int clampedMs = Math.Clamp(timeoutMilliseconds, 50, 15000);
                using CancellationTokenSource cts = new CancellationTokenSource(clampedMs);
                try
                {
                    EnsureConnectedAsync(cts.Token).GetAwaiter().GetResult();

                    byte[] payload = Encoding.UTF8.GetBytes(request.ToJsonString());
                    _socket.SendAsync(new ArraySegment<byte>(payload), WebSocketMessageType.Text, endOfMessage: true, cts.Token)
                        .GetAwaiter()
                        .GetResult();

                    using MemoryStream ms = new MemoryStream();
                    byte[] buffer = new byte[8192];
                    while (true)
                    {
                        WebSocketReceiveResult recv = _socket.ReceiveAsync(new ArraySegment<byte>(buffer), cts.Token)
                            .GetAwaiter()
                            .GetResult();

                        if (recv.MessageType == WebSocketMessageType.Close)
                        {
                            ResetBrokenSocketUnsafe();
                            return null;
                        }

                        if (ms.Length + recv.Count > MaxFrameBytes)
                            throw new InvalidOperationException($"WebSocket JSON-RPC response exceeded {MaxFrameBytes} bytes limit.");

                        ms.Write(buffer, 0, recv.Count);
                        if (recv.EndOfMessage)
                            break;
                    }

                    if (ms.Length == 0)
                        return null;

                    string text = Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length);
                    return JsonNode.Parse(text) as JsonObject;
                }
                catch
                {
                    ResetBrokenSocketUnsafe();
                    throw;
                }
            }
        }

        private void ResetBrokenSocketUnsafe()
        {
            try { _socket?.Abort(); } catch { }
            try { _socket?.Dispose(); } catch { }
            _socket = null;
        }

        private async Task EnsureConnectedAsync(CancellationToken ct)
        {
            if (_socket != null && _socket.State == WebSocketState.Open)
                return;

            _socket?.Dispose();
            _socket = new ClientWebSocket();
            await _socket.ConnectAsync(_endpoint, ct).ConfigureAwait(false);
        }

        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed)
                    return;
                _disposed = true;
                try
                {
                    if (_socket != null && _socket.State == WebSocketState.Open)
                    {
                        using CancellationTokenSource cts = new CancellationTokenSource(300);
                        _socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Duel ended", cts.Token).GetAwaiter().GetResult();
                    }
                }
                catch
                {
                }
                finally
                {
                    _socket?.Dispose();
                    _socket = null;
                }
            }
        }
    }

    /// <summary>
    /// 基于受控本地子进程 <c>stdin</c>/<c>stdout</c> 行分隔 JSON-RPC（NDJSON）传输。
    /// 强制禁用 Shell 解释执行（<c>UseShellExecute = false</c>），并在对局结束时自动回收子进程。
    /// </summary>
    public sealed class StdioProcessJsonRpcBotTransport : IJsonRpcBotTransport
    {
        private const int MaxLineChars = 512 * 1024;
        private readonly object _sync = new object();
        private readonly string _executable;
        private readonly IReadOnlyList<string> _arguments;
        private readonly string _workingDirectory;
        private Process _process;
        private bool _disposed;

        public StdioProcessJsonRpcBotTransport(string executable, IEnumerable<string> arguments = null, string workingDirectory = null)
        {
            if (string.IsNullOrWhiteSpace(executable))
                throw new ArgumentException("Executable cannot be empty.", nameof(executable));

            string trimmedExec = executable.Trim();
            if (trimmedExec.IndexOfAny(new[] { '&', '|', ';', '`', '$', '\r', '\n', '>', '<' }) >= 0)
                throw new ArgumentException("Executable path contains forbidden shell metacharacters.", nameof(executable));

            _executable = trimmedExec;
            List<string> argList = new List<string>();
            if (arguments != null)
            {
                foreach (string a in arguments)
                {
                    if (a != null)
                        argList.Add(a);
                }
            }
            _arguments = argList;
            _workingDirectory = string.IsNullOrWhiteSpace(workingDirectory) ? Directory.GetCurrentDirectory() : Path.GetFullPath(workingDirectory);
        }

        public JsonObject SendRequest(JsonObject request, int timeoutMilliseconds)
        {
            lock (_sync)
            {
                if (_disposed)
                    return null;

                EnsureProcessStarted();
                try
                {
                    string line = request.ToJsonString();
                    _process.StandardInput.WriteLine(line);
                    _process.StandardInput.Flush();

                    int clampedMs = Math.Clamp(timeoutMilliseconds, 50, 15000);
                    Task<string> readTask = _process.StandardOutput.ReadLineAsync();
                    if (!readTask.Wait(clampedMs))
                    {
                        KillProcessUnsafe();
                        throw new TimeoutException($"Stdio JSON-RPC child process '{_executable}' timed out after {clampedMs}ms.");
                    }

                    string responseLine = readTask.GetAwaiter().GetResult();
                    if (string.IsNullOrWhiteSpace(responseLine))
                        return null;
                    if (responseLine.Length > MaxLineChars)
                        throw new InvalidOperationException("Stdio JSON-RPC response line exceeded maximum length.");

                    return JsonNode.Parse(responseLine) as JsonObject;
                }
                catch
                {
                    KillProcessUnsafe();
                    throw;
                }
            }
        }

        private void KillProcessUnsafe()
        {
            try
            {
                if (_process != null && !_process.HasExited)
                    _process.Kill(entireProcessTree: true);
            }
            catch
            {
            }
            finally
            {
                try { _process?.Dispose(); } catch { }
                _process = null;
            }
        }

        private void EnsureProcessStarted()
        {
            if (_process != null && !_process.HasExited)
                return;

            _process?.Dispose();
            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = _executable,
                WorkingDirectory = _workingDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardInputEncoding = new UTF8Encoding(false),
                StandardOutputEncoding = new UTF8Encoding(false)
            };

            for (int i = 0; i < _arguments.Count; i++)
                psi.ArgumentList.Add(_arguments[i]);

            _process = Process.Start(psi)
                ?? throw new InvalidOperationException($"Failed to start JSON-RPC bot process '{_executable}'.");

            // 异步消费 stderr 防止缓冲区写满死锁，并转发到 WindBot 调试日志
            _ = Task.Run(async () =>
            {
                try
                {
                    while (_process != null && !_process.HasExited)
                    {
                        string errLine = await _process.StandardError.ReadLineAsync().ConfigureAwait(false);
                        if (errLine == null)
                            break;
                        Logger.DebugWriteLine($"[PolyglotStdio:{_executable}] {errLine}");
                    }
                }
                catch
                {
                }
            });
        }

        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed)
                    return;
                _disposed = true;
                try
                {
                    if (_process != null && !_process.HasExited)
                        _process.Kill(entireProcessTree: true);
                }
                catch
                {
                }
                finally
                {
                    _process?.Dispose();
                    _process = null;
                }
            }
        }
    }
}
