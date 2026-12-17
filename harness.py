"""A single-turn DeepSeek Harness SDK client for the Windows preview."""

import asyncio
import base64
import json
import re
import tempfile
import uuid
import winreg
from pathlib import Path

from freefall.commands import NORM1000
from freefall.providers.base import ProviderError, StreamTiming

CLI = r"resources\app.asar\dsh\node_modules\@deepseek-ai\dsh-desktop-host\lib\cli.js"
PATCH = [{"id": "tool-registry-native", "config": {"allow": []}}] + [
    {"id": name, "disabled": True}
    for name in (
        "tool-registry-ptc",
        "mcp-manager",
        "agent-instructions",
        "skill-filesystem",
        "session-log-deepseek",
        "session-telemetry-otel",
    )
]


def installed_exe() -> Path:
    """Resolve a per-user or machine install, including custom drive locations."""
    uninstall = r"Software\Microsoft\Windows\CurrentVersion\Uninstall"
    for hive in (winreg.HKEY_CURRENT_USER, winreg.HKEY_LOCAL_MACHINE):
        try:
            with winreg.OpenKey(hive, uninstall) as root:
                for index in range(winreg.QueryInfoKey(root)[0]):
                    try:
                        with winreg.OpenKey(root, winreg.EnumKey(root, index)) as item:
                            if winreg.QueryValueEx(item, "DisplayName")[0] != "DeepSeek Harness":
                                continue
                            exe = Path(winreg.QueryValueEx(item, "InstallLocation")[0]) / "DeepSeek Harness.exe"
                            if exe.is_absolute() and exe.is_file():
                                return exe
                    except OSError:
                        continue
        except OSError:
            continue
    raise ProviderError("DeepSeek Harness desktop installation not found")


async def exchange(proc, number, method, params):
    """Collect only model text. Never authorize a tool, approval or other server request."""
    request = dict(jsonrpc="2.0", id=number, method=method, params=params)
    proc.stdin.write((json.dumps(request, ensure_ascii=False) + "\n").encode())
    await proc.stdin.drain()
    replies = []
    while raw := await proc.stdout.readline():
        if not raw.startswith(b"{"):
            continue
        packet = json.loads(raw)
        if "method" in packet and "id" in packet:
            raise ProviderError("Harness requested an action outside preview mode")
        if packet.get("id") == number:
            if "error" in packet:
                raise ProviderError(f"Harness {method} failed. Check your sign-in and model settings.")
            if (
                method == "initialize"
                and packet.get("result", {}).get("serverInfo", {}).get("name") != "deepseek-harness-sdk-runtime"
            ):
                raise ProviderError("Unexpected Harness SDK runtime")
            return replies
        event = packet.get("params", {}).get("event", {})
        if event.get("type") == "assistant/message":
            message = event["data"]["message"]
            if message.get("source", {}).get("provider") != "deepseek-account":
                raise ProviderError("Harness did not use the DeepSeek account")
            for block in message["content"]:
                if block.get("type") == "text":
                    replies.append(block["text"])
    raise ProviderError("Harness SDK exited before replying")


def has_tool_markup(text):
    return bool(re.search(r"<[^>\n]{0,20}(?:DSML|tool_calls?\b|function_calls?\b|invoke\s+name\s*=)", text, re.I))


class HarnessProvider:
    name = "harness:deepseek-flash"
    supports_images = True
    supports_audio_in = False
    coordinate_space = NORM1000

    def __init__(self, exe, env, effort):
        self.exe = exe
        self.env = env
        self.effort = effort
        self.lock = asyncio.Lock()
        self.proc = self.temp = None
        self.number = 0
        self.foreground = None
        self.timing = StreamTiming()

    async def stream(self, messages, *, images=(), tools=(), max_tokens=800):
        self.timing = StreamTiming()
        text = "\n\n".join(f"[{m.role}] {m.content}" for m in messages)
        if images:
            text += (
                "\n\nUse the latest screenshot as evidence. No network tools, XML or DSML. "
                "For an information request, if the answer is visible, report it immediately without clicking "
                "or toggling the control that displays it. Do not repeat navigation already completed. "
                "If the requested item cannot be identified, ask which one rather than guessing. "
                "Follow the response format required by the system message."
            )
        if images and self.foreground:
            foreground, self.foreground = self.foreground, None
            text += (
                "\n\nWindows verified the foreground application immediately before this task: "
                + json.dumps(foreground, ensure_ascii=False)
                + ". Switching to this app is COMPLETE. The original request includes that completed step. "
                "Do not use Alt+Tab or relaunch to reach it again. Work from the latest image inside this app. "
                "If content is loading, wait for a fresh frame. If the requested information is visible, "
                "report it directly. If a different app is required later, follow the user's request."
            )
        blocks = [
            dict(
                type="image",
                mimeType="image/jpeg",
                data=base64.b64encode(frame.jpeg).decode(),
            )
            for frame in images
        ]
        blocks.append(dict(type="text", text=text))
        for attempt in range(2):
            reply = await self.complete(blocks)
            if not has_tool_markup(reply):
                self.timing.mark_token()
                yield reply
                self.timing.mark_done()
                return
            if not attempt:
                blocks.append(
                    dict(
                        type="text",
                        text="Your prior reply was an unusable tool call. Tools and web browsing are unavailable. Return only the requested plain response format. No DSML or XML. Never pretend a lookup was performed.",
                    )
                )
        raise ProviderError(
            "Harness returned a tool request instead of an answer. 模型未给出有效回复，工具请求未执行。"
        )

    async def rpc(self, method, params):
        self.number += 1
        return await exchange(self.proc, self.number, method, params)

    async def connect(self):
        if self.proc and self.proc.returncode is None:
            return
        await self.close()
        self.temp = tempfile.TemporaryDirectory(prefix="freefall-", ignore_cleanup_errors=True)
        cwd = self.temp.name
        patch = Path(cwd) / "preview.yml"
        patch.write_text(json.dumps(PATCH), encoding="utf-8")
        self.proc = await asyncio.create_subprocess_exec(
            str(self.exe), "--expose-internals", str(self.exe.parent / CLI), "sdk", "--patch", str(patch),
            env=dict(self.env, ELECTRON_RUN_AS_NODE="1", DSH_PRIMARY_RUNTIME=""), cwd=cwd,
            stdin=asyncio.subprocess.PIPE, stdout=asyncio.subprocess.PIPE, stderr=asyncio.subprocess.DEVNULL,
            limit=32 * 1024 * 1024,
        )
        options = dict(cwd=cwd, provider="deepseek-account", model="deepseek-flash", approvalRequests=True)
        if self.effort:
            options["reasoningEffort"] = self.effort
        await self.rpc("initialize", options)

    async def close(self):
        if self.proc:
            if self.proc.returncode is None:
                self.proc.kill()
            await self.proc.wait()
            self.proc = None
        if self.temp:
            self.temp.cleanup()
            self.temp = None

    async def complete(self, blocks):
        async with self.lock:
            try:
                async with asyncio.timeout(110):
                    await self.connect()
                    sid = "session-" + str(uuid.uuid4())
                    replies = await self.rpc("session/prompt", dict(sessionId=sid, contentBlocks=blocks))
                    replies += await self.rpc("session/wait", dict(sessionId=sid))
            except BaseException:
                await self.close()
                raise
        if not replies:
            raise ProviderError("No Harness reply. Check your DeepSeek account and quota.")
        return "\n".join(replies)
