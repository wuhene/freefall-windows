"""Freefall Live desktop worker. Only the parent UI supplies configuration, over stdin."""

import asyncio
import importlib.util
import json
import os
import secrets
import subprocess
import sys
from pathlib import Path
from urllib.parse import urlsplit

from freefall.config import Config
from freefall.providers import VENDORS, chatgpt, get_provider
from freefall.providers.base import Message
from freefall.server import Hub, listen

ROOT = Path(sys.executable).parents[2]
LOCAL = Path(os.environ["LOCALAPPDATA"]) / "FreefallDesk"


def codex_path() -> Path:
    """Prefer the latest desktop runtime. Its version determines the model catalog."""
    root = Path(os.environ["LOCALAPPDATA"]) / "OpenAI" / "Codex" / "bin"
    desktop = [p for p in root.glob("*/codex.exe") if p.is_file()]
    if desktop:
        return max(desktop, key=lambda p: p.stat().st_mtime_ns)
    npm = (
        Path(os.environ["APPDATA"])
        / r"npm\node_modules\@openai\codex\node_modules\@openai\codex-win32-x64\vendor\x86_64-pc-windows-msvc\bin\codex.exe"
    )
    if not npm.is_file():
        raise RuntimeError("No Windows x64 Codex CLI found in Codex Desktop or npm")
    return npm


def windows_codex() -> None:
    """Bind this worker to the chosen CLI only after verifying its publisher."""
    path = codex_path()
    env = verified_environment(path, "OpenAI OpCo, LLC")
    chatgpt.child_env = lambda *args, **kw: env.copy()
    chatgpt.find_codex = lambda config: str(path)


def verified_environment(path, publisher):
    system = Path(os.environ["SystemRoot"]) / "System32"
    env = {
        k: os.environ[k]
        for k in (
            "APPDATA",
            "LOCALAPPDATA",
            "USERPROFILE",
            "SYSTEMROOT",
            "TEMP",
            "TMP",
            "HTTPS_PROXY",
            "HTTP_PROXY",
            "NO_PROXY",
        )
        if k in os.environ
    }
    if publisher.startswith("OpenAI") and "CODEX_HOME" in os.environ:
        env["CODEX_HOME"] = os.environ["CODEX_HOME"]
    env["PATH"] = os.pathsep.join([str(system), str(path.parent)])
    check = r"""$s=Get-AuthenticodeSignature -LiteralPath $env:CHECK_FILE
if ($s.Status -ne 'Valid' -or !$s.SignerCertificate.Subject.StartsWith($env:EXPECTED_CN)) {exit 1}"""
    result = subprocess.run(
        [
            system / r"WindowsPowerShell\v1.0\powershell.exe",
            "-NoProfile",
            "-NonInteractive",
            "-Command",
            check,
        ],
        env=dict(env, CHECK_FILE=str(path), EXPECTED_CN=f'CN="{publisher}",'),
        capture_output=True,
        timeout=25,
    )
    if result.returncode:
        raise RuntimeError(f"{publisher} signature validation failed")
    return env


def register_harness(effort):
    """Register only for the lifetime of this worker, using the embedded provider registry."""
    module_name = "freefall.providers.desktop_harness"
    spec = importlib.util.spec_from_file_location(module_name, Path(__file__).with_name("harness.py"))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    exe = module.installed_exe()
    env = verified_environment(exe, "Hangzhou DeepSeek Artificial Intelligence Co., Ltd.")
    module.provider = module.HarnessProvider(exe, env, effort)
    module.create = lambda model, config: module.provider
    sys.modules[module_name] = module
    VENDORS["harness"] = "desktop_harness"


class ActivitySocket:
    """Surface commands while retaining the native client's mode and safety checks."""

    def __init__(self, socket, native=False, autonomous=False):
        self.autonomous = autonomous
        self.native = native
        self.last_done = None
        self.said = ""
        self.socket = socket
        self.error = None

    def __getattr__(self, name):
        return getattr(self.socket, name)

    def __aiter__(self):
        return self.socket.__aiter__()

    async def send(self, raw):
        packet = json.loads(raw)
        kind, payload = packet.get("type"), packet.get("data", {})
        if self.native and kind == "live.transcript" and payload.get("final"):
            print(payload["text"], flush=True)
        if kind == "error":
            self.error = payload.get("message") or "Task failed"
            if self.native:
                print(self.error, flush=True)
        if packet.get("type") == "say":
            self.said = packet["data"].get("text", "")
            print(self.said, flush=True)
        if packet.get("type") == "confirm.request":
            prefix = ("Auto-approved / 自主执行 · " if self.autonomous else
                      "Blocked / 已拦截（自主执行未开启） · ")
            print(prefix + packet["data"]["summary"], flush=True)
        if packet.get("type") == "computer.commands":
            for cmd in packet["data"]["cmds"]:
                line = cmd.get("line", "")
                if line.startswith("done "):
                    if self.last_done == line:
                        continue
                    self.last_done = line
                if not line.startswith("say "):
                    print("› " + line, flush=True)
        await self.socket.send(raw)


async def run(data: dict) -> None:
    zh = data.get("zh", False)
    vendor, model, url, key = [data.get(k, "").strip() for k in ("vendor", "model", "url", "key")]
    control = data.get("control") is True
    if control and (vendor == "fake" or data.get("test") or not data.get("task", "").strip()):
        raise ValueError("Control requires an explicit task and a real provider")
    cfg = Config(
        provider=vendor + ":" + model,
        decider="local",
        confirmations=not (control and data.get("autonomous") is True and not data.get("preview")),
        grounder="",
        data_dir=str(LOCAL),
        log_sessions=False,
    )
    effort = data.get("effort") or ""
    for name in list(os.environ):
        if name.startswith("FREEFALL_") or any(name in a for a in cfg.key_envs.values()):
            os.environ.pop(name)
    if vendor == "chatgpt":
        cfg.codex_effort = effort
        windows_codex()
        cli = get_provider(cfg.provider, cfg)
        client = await cli._client()
        if client.account.get("type") not in ("chatgpt", "chatgptAuthTokens"):
            raise RuntimeError("Sign in to Codex with ChatGPT")
        print(
            "已连接 Codex · 当前账户授权有效" if zh else "Codex connected via ChatGPT",
            flush=True,
        )
        if data.get("test"):
            models = await client.request("model/list", {"limit": 100})
            visible = [m for m in models["data"] if not m.get("hidden")]
            print(
                "EFFORTS="
                + json.dumps(
                    {
                        m["model"]: [e["reasoningEffort"] for e in m.get("supportedReasoningEfforts", [])]
                        for m in visible
                    }
                )
            )
            print("MODELS=" + json.dumps([m["model"] for m in visible]))
            return
    elif vendor == "harness":
        if model != "deepseek-flash" or effort not in ("", "off", "low", "high", "max"):
            raise ValueError("Unsupported Harness model or effort")
        register_harness(effort)
        # Session.require_key needs an account marker for third-party providers.
        # Only the signed SDK accesses the actual local credentials.
        cfg.key_envs["harness"] = ["FREEFALL_HARNESS_ACCOUNT"]
        os.environ["FREEFALL_HARNESS_ACCOUNT"] = "local-sdk"
        if data.get("test"):
            provider = get_provider(cfg.provider, cfg)
            reply = [s async for s in provider.stream([Message("user", "Reply with OK only.")])]
            if not "".join(reply).strip():
                raise RuntimeError("Empty Harness reply")
            print("DeepSeek Harness 已通过本机账号回复" if zh else "DeepSeek Harness account replied")
            return
    elif vendor != "fake":
        u = urlsplit(url)
        if (
            not u.hostname
            or u.username is not None
            or u.query
            or u.fragment
            or "\\" in url
            or not (u.scheme == "https" or (u.scheme == "http" and u.hostname in ("localhost", "127.0.0.1", "::1")))
        ):
            raise ValueError(
                "请使用 HTTPS 或本机 HTTP 地址，勿附带密钥或查询参数"
                if zh
                else "Use HTTPS or loopback HTTP without credentials or query strings"
            )
        if not model:
            raise ValueError("请填写模型 ID" if zh else "Enter a model ID")
        api = "gemini" if vendor == "gemini-live" else vendor
        cfg.base_urls[api] = url.rstrip("/")
        cfg.base_url(api)
        if key:
            os.environ[cfg.key_envs[api][0]] = key
        if vendor == "gemini-live":
            if data.get("test"):
                from freefall.live import make_backend
                backend = make_backend(cfg.provider, cfg)
                try:
                    await asyncio.wait_for(backend.connect("Connection test", []), 20)
                    print("Gemini Live 已连接" if zh else "Gemini Live connected")
                finally:
                    await backend.close()
                return
            if not data.get("live"):
                raise ValueError("Enable Live session")
            cfg.live_provider = cfg.provider
        if data.get("test"):
            provider = get_provider(cfg.provider, cfg)
            chunks = [x async for x in provider.stream([Message("user", "Reply OK")], max_tokens=32)]
            if not "".join(chunks).strip():
                raise RuntimeError("模型未返回文本，请检查模型 ID" if zh else "No text response. Check the model ID.")
            print("连接成功 · 模型已回复" if zh else "Model replied")
            return
    if vendor != "fake":
        spec = importlib.util.spec_from_file_location("desktop_control", Path(__file__).with_name("desktop_control.py"))
        controller = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(controller)
        await desktop(cfg, data, controller)
        return
    hub = Hub(cfg)
    claimed = False

    async def accept(socket):
        nonlocal claimed
        if claimed:
            await socket.close(1008, "Single session only")
            return
        claimed = True
        await hub.websocket(ActivitySocket(socket))

    async with listen(accept, "127.0.0.1", 0, max_size=8 << 20, origins=[None]) as server:
        port = server.sockets[0].getsockname()[1]
        args = [
            str(ROOT / "bin" / "freefall-windows.exe"),
            "--brain",
            f"ws://127.0.0.1:{port}/v1/session",
            "--seconds",
            "120",
            "--mode",
            "dry-run",
            "--text",
            data.get("task") or "hi",
        ]
        if vendor == "fake":
            args.append("--fake")
        print("正在处理任务…" if zh else "Planning…", flush=True)
        proc = await asyncio.create_subprocess_exec(
            *args,
            stdout=subprocess.PIPE,
            stderr=subprocess.STDOUT,
            env={k: v for k, v in os.environ.items() if k not in sum(cfg.key_envs.values(), [])},
        )
        async for line in proc.stdout:
            s = line.decode("utf-8", "replace").strip()
            if s.startswith(("Freefall is sharing", "session ")):
                continue
            if key:
                s = s.replace(key, "***")
            if " ok=true" in s:
                if control:
                    print("✓ " + s, flush=True)
                continue
            print(s.removeprefix("say: "), flush=True)
        if await proc.wait():
            raise RuntimeError(
                "任务未完成，请检查模型和目标窗口" if zh else "Task failed. Check the model and target window."
            )


async def next_input(session, proc):
    """A disconnected capture client must also end an idle worker."""
    # Wait for bytes on the WPF pipe without blocking an executor thread
    # on an idle stdin after the native client or Live backend disconnects.
    import ctypes
    import msvcrt

    if hasattr(sys.stdin, "fileno") and sys.stdin is sys.__stdin__:
        handle = ctypes.c_void_p(msvcrt.get_osfhandle(sys.stdin.fileno()))
        count = ctypes.c_ulong()
        while not count.value:
            if proc.returncode is not None or session.live is None:
                raise RuntimeError("Live disconnected / 实时会话已断开")
            if not ctypes.windll.kernel32.PeekNamedPipe(handle, None, 0, None, ctypes.byref(count), None):
                return b""
            if not count.value:
                await asyncio.sleep(0.05)
    return await asyncio.to_thread(sys.stdin.buffer.readline)


async def desktop(cfg, data, controller, *, fixture=False):
    token = secrets.token_hex(32)
    hub = Hub(cfg, owner_token=token)
    sockets = []
    native = data["vendor"] == "gemini-live"
    autonomous = data.get("control") is True and not cfg.confirmations

    async def accept(socket):
        if sockets:
            await socket.close(1008, "Single session only")
            return
        wrapper = ActivitySocket(socket, native, autonomous)
        sockets.append(wrapper)
        await hub.websocket(wrapper)

    async with listen(accept, "127.0.0.1", 0, max_size=8 << 20, origins=[None]) as server:
        port = server.sockets[0].getsockname()[1]
        proc = await asyncio.create_subprocess_exec(
            str(ROOT / "bin" / "freefall-session.exe"),
            stdin=subprocess.PIPE, stdout=subprocess.DEVNULL, stderr=subprocess.PIPE,
            env={k: v for k, v in os.environ.items() if k not in sum(cfg.key_envs.values(), [])},
        )
        try:
            mode = "autonomous" if autonomous else "drive" if data.get("control") else "preview"
            source = "fixture" if fixture else "real"
            proc.stdin.write(f"ws://127.0.0.1:{port}/v1/session\n{token}\n{mode}\n{source}\n".encode())
            await proc.stdin.drain()
            async with asyncio.timeout(18):
                while True:
                    if proc.returncode is not None:
                        raise RuntimeError((await proc.stderr.read()).decode() or "Capture stopped")
                    session = next((s for s in hub.sessions if s.owner and s.ring.newest()), None)
                    if session:
                        break
                    await asyncio.sleep(0.05)
            if native:
                await asyncio.wait_for(session.live_start(cfg.live_provider), 30)
                backend = session.live.backend
                async with asyncio.timeout(12):
                    while not session.live.metrics.frames_sent:
                        await asyncio.sleep(0.05)
            else:
                backend = await asyncio.wait_for(controller.attach(session, data), 30)
            task = data["task"]
            while task:
                sockets[0].error = sockets[0].last_done = None
                sockets[0].said = ""
                if data.get("control"):
                    enabled = autonomous and session.owner and session.mode == "drive" and not session.confirmations
                    if enabled != autonomous:
                        raise RuntimeError("Desktop permission mismatch / 桌面会话权限不一致，请重启客户端")
                    if data.get("zh"):
                        print("桌面接管 · 自主执行已开启" if enabled else "桌面接管 · 自主执行未开启，需确认的操作会被拦截", flush=True)
                    else:
                        print("Desktop control · Auto-approve on" if enabled else
                              "Desktop control · Auto-approve off, confirmations will be blocked", flush=True)
                await asyncio.wait_for(backend.send_text(task), 150)
                if sockets[0].error:
                    raise RuntimeError(sockets[0].error)
                if not native and "history" in data and data.get("windowToken") and not data.get("preview"):
                    answer = backend.answer or sockets[0].said
                    if not answer and sockets[0].last_done:
                        answer = sockets[0].last_done[5:].strip().strip('"')
                    if answer:
                        print(data["windowToken"] + json.dumps(["answer", answer[:800]]), flush=True)
                if not data.get("live"):
                    break
                print(data["windowToken"] + json.dumps(["ready", str(session.ring.newest().seq)]), flush=True)
                raw = await next_input(session, proc)
                next_turn = json.loads(raw) if raw else ""
                if isinstance(next_turn, dict):
                    data["history"] = next_turn.get("history", [])
                    task = next_turn["task"]
                else:
                    data.pop("history", None)
                    task = next_turn
                if not isinstance(task, str) or session not in hub.sessions or not session.live:
                    raise RuntimeError("Session ended")
        finally:
            proc.stdin.close()
            try:
                await asyncio.wait_for(proc.wait(), 3)
            except TimeoutError:
                proc.kill()
                await proc.wait()


async def main(data: dict) -> None:
    try:
        await asyncio.wait_for(run(data), None if data.get('live') else 200)
    finally:
        module = sys.modules.get("freefall.providers.desktop_harness")
        if module:
            await module.provider.close()
        await chatgpt.close_all()


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    data = json.loads(sys.stdin.buffer.readline().decode("utf-8-sig"))
    try:
        asyncio.run(main(data))
    except Exception as e:
        error = str(e) or type(e).__name__
        if data.get("key"):
            error = error.replace(data["key"], "***")
        print(("错误 · " if data.get("zh") else "Error · ") + error[:500])
        sys.exit(1)
