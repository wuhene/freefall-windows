"""Offline integration tests run with the embedded Windows interpreter."""

import asyncio
import json
import os
import runpy
import subprocess
import sys
import tempfile
import threading
import unittest
from http.server import BaseHTTPRequestHandler, HTTPServer
from pathlib import Path
from unittest.mock import AsyncMock, MagicMock, patch


def worker(**data):
    return subprocess.run(
        [
            sys.executable,
            "-I",
            "-B",
            "-X",
            "utf8",
            str(Path(__file__).with_name("bridge.py")),
        ],
        input=json.dumps(data) + "\n",
        capture_output=True,
        encoding="utf-8",
        timeout=30,
    )


@unittest.skipUnless(
    sys.platform == "win32" and Path(sys.executable).parents[2].joinpath("bin/freefall-windows.exe").exists(),
    "requires extracted Windows runtime",
)
class DesktopTests(unittest.TestCase):
    def test_control_requires_explicit_task(self):
        result = worker(vendor="chatgpt", control=True, task="")
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("explicit task", result.stdout)

    def test_demo_cannot_control(self):
        result = worker(vendor="fake", model="demo", control=True, task="Test")
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("real provider", result.stdout)

    def test_live_native_session(self):
        """Two turns through upstream Rust capture, the Hub and LiveAgent, offline."""
        import io
        from types import SimpleNamespace
        from freefall.config import Config

        bridge = runpy.run_path(str(Path(__file__).with_name("bridge.py")))
        screen = runpy.run_path(str(Path(__file__).with_name("desktop_control.py")))
        seen = []

        async def attach(session, data):
            nonlocal active
            active = session
            return await screen["attach"](session, data)

        active = None

        async def answer(cfg, task, frame, control):
            # An unchanged fixture reuses the previous changed frame while capture advances.
            seq = active.ring.newest().seq
            seen.append((task, seq, frame.width, control))
            self.assertIsNotNone(await active.ring.wait_for(lambda current: current.seq > seq, timeout=5))
            return "answer", "blue"

        data = dict(vendor="fake", model="demo", task="first", live=True, windowToken="TEST")
        payload = {"task": "second", "history": [{"request": "first", "answer": "blue", "status": "completed"}]}
        fake_input = io.TextIOWrapper(io.BytesIO((json.dumps(payload) + "\n").encode()))
        with (
            patch.object(sys, "stdin", fake_input),
            patch.dict(screen["decide"].__globals__, decide=answer),
            patch("builtins.print") as output,
            tempfile.TemporaryDirectory() as folder,
        ):
            cfg = Config(provider="fake:demo", decider="local", grounder="", data_dir=folder, log_sessions=False)
            asyncio.run(bridge["desktop"](cfg, data, SimpleNamespace(attach=attach), fixture=True))
        self.assertEqual(len(seen), 2)
        self.assertEqual(seen[0][0], "first")
        self.assertIn("blue", seen[1][0])
        self.assertTrue(seen[1][0].endswith("second"))
        self.assertGreater(seen[1][1], seen[0][1])
        self.assertEqual(seen[0][2:], (1280, False))
        self.assertEqual(sum(c.args[0] == "blue" for c in output.call_args_list), 2)

    def test_followup_context(self):
        context = runpy.run_path(str(Path(__file__).with_name("desktop_control.py")))["turn_context"]
        request = "Open his chat"
        self.assertEqual(context({}, request), request)
        prior = [{"request": "expired"}] + [{"request": "old"}] * 4 + [
            {"request": "Read DemoChat", "app": "DemoChat", "status": "completed", "answer": "Contact Sam"},
            {"request": "Look at Sam", "app": "DemoChat", "status": "stopped", "answer": "not confirmed"},
        ]
        message = context({"history": prior}, request)
        self.assertIn("DemoChat", message)
        self.assertIn("Contact Sam", message)
        self.assertIn("stopped", message)
        self.assertNotIn("expired", message)
        self.assertNotIn("not confirmed", message)
        self.assertTrue(message.endswith(request))

    def test_model_selects_app_method(self):
        m = runpy.run_path(str(Path(__file__).with_name("desktop_control.py")))
        switch = m["switch_application"]
        session = MagicMock()
        session.ring.newest.return_value = MagicMock(width=1280, height=720)
        session.live.frame_held.return_value = False
        session.live_act = AsyncMock(return_value=["command (ok)"])
        point = "point 206 1410 2560 1440"
        ui = AsyncMock(side_effect=[True, point, point, True, "no"])
        with patch.dict(switch.__globals__, request_window=ui), patch("builtins.print"):
            self.assertTrue(asyncio.run(switch(session, {}, "launch", "Demo")))
            session.live_act.assert_not_awaited()
            self.assertTrue(asyncio.run(switch(session, {}, "taskbar", "Demo")))
            self.assertEqual([call.args[0] for call in session.live_act.await_args_list],
                             [["move 103 705"], ["click 103 705 left"]])
            self.assertFalse(asyncio.run(switch(session, {}, "taskbar", "Demo")))
            self.assertEqual([call.args[1] for call in ui.await_args_list],
                             ["launch", "taskbar", "taskbar", "verify", "taskbar"])

    def test_read_only_mode_rejects_action(self):
        decision = runpy.run_path(str(Path(__file__).with_name("desktop_control.py")))["decision"]
        with self.assertRaises(RuntimeError):
            decision("ACT", False)
        with self.assertRaises(RuntimeError):
            decision("TASKBAR Demo", False)
        self.assertEqual(decision('say "answer"', True), ("answer", "answer"))

    def test_harness_structured_decisions(self):
        m = runpy.run_path(str(Path(__file__).with_name("desktop_control.py")))
        decide = m["decide"]
        cfg = MagicMock(provider="harness:deepseek-flash")

        async def stream(*args, **kwargs):
            yield next(outputs)

        outputs = iter(['{"intent":"answer","text":"347"}', '{"intent":"act"}', '{"intent":"act"}'])
        with patch.dict(decide.__globals__, get_provider=MagicMock(return_value=MagicMock(stream=stream))):
            self.assertEqual(asyncio.run(decide(cfg, "same words", object(), True)), ("answer", "347"))
            self.assertEqual(asyncio.run(decide(cfg, "same words", object(), True)), ("act", ""))
            with self.assertRaises(RuntimeError):
                asyncio.run(decide(cfg, "same words", object(), False))

    def test_harness_foreground_only_on_first_frame(self):
        m = runpy.run_path(str(Path(__file__).with_name("harness.py")))
        provider = m["HarnessProvider"](None, {}, "off")
        provider.foreground = "Demo"
        provider.complete = AsyncMock(return_value='done "ok"')

        async def submit():
            for _ in range(2):
                _ = [s async for s in provider.stream([], images=[MagicMock(jpeg=b"abc")])]

        asyncio.run(submit())
        texts = [call.args[0][-1]["text"] for call in provider.complete.await_args_list]
        self.assertIn('foreground application immediately before this task: "Demo"', texts[0])
        self.assertNotIn("foreground application", texts[1])

    def test_harness_discards_markup_before_retry(self):
        m = runpy.run_path(str(Path(__file__).with_name("harness.py")))
        p = m["HarnessProvider"](None, {}, None)
        markup = '<｜DSML｜invoke name="web_fetch">'

        async def collect():
            return [piece async for piece in p.stream([])]

        p.complete = AsyncMock(side_effect=[markup, 'say "visible answer"'])
        self.assertEqual(asyncio.run(collect()), ['say "visible answer"'])
        p.complete = AsyncMock(return_value=markup)
        with self.assertRaises(m["ProviderError"]):
            asyncio.run(collect())
        self.assertEqual(p.complete.await_count, 2)

    def test_desktop_precedes_npm_and_follows_updates(self):
        bridge = runpy.run_path(str(Path(__file__).with_name("bridge.py")))
        with (
            tempfile.TemporaryDirectory() as folder,
            patch.dict(os.environ, LOCALAPPDATA=folder, APPDATA=folder),
        ):
            with self.assertRaisesRegex(RuntimeError, "No Windows"):
                bridge["codex_path"]()
            with patch.object(Path, "is_file", return_value=True):
                self.assertIn("npm", bridge["codex_path"]().parts)
            root = Path(folder) / "OpenAI" / "Codex" / "bin"
            for timestamp, version in enumerate(("older", "newer"), start=1):
                exe = root / version / "codex.exe"
                exe.parent.mkdir(parents=True)
                exe.touch()
                os.utime(exe, (timestamp, timestamp))
                self.assertEqual(bridge["codex_path"](), exe)

    def test_codex_rejects_invalid_signature(self):
        bridge = runpy.run_path(str(Path(__file__).with_name("bridge.py")))
        with (
            patch.object(Path, "is_file", return_value=True),
            patch.object(subprocess, "run", return_value=subprocess.CompletedProcess([], 1)),
        ):
            with self.assertRaisesRegex(RuntimeError, "signature"):
                bridge["windows_codex"]()

    def test_codex_model_list_without_capture(self):
        bridge = runpy.run_path(str(Path(__file__).with_name("bridge.py")))
        client = MagicMock()
        client.account = {"type": "chatgpt"}
        client.request = AsyncMock(
            return_value={
                "data": [
                    {"model": "demo", "supportedReasoningEfforts": [{"reasoningEffort": "high"}]},
                    {"model": "private", "hidden": True},
                ]
            }
        )
        provider = MagicMock()
        provider._client = AsyncMock(return_value=client)
        run = bridge["run"]
        with (
            patch.dict(os.environ),
            patch.dict(
                run.__globals__,
                windows_codex=MagicMock(),
                get_provider=MagicMock(return_value=provider),
            ),
            patch("builtins.print") as output,
        ):
            asyncio.run(run({"vendor": "chatgpt", "test": True, "effort": "high"}))
            output.assert_any_call('EFFORTS={"demo": ["high"]}')
            self.assertEqual(run.__globals__["get_provider"].call_args.args[1].codex_effort, "high")
            output.assert_called_with('MODELS=["demo"]')

    def test_harness_rejects_tool_requests(self):
        module = runpy.run_path(str(Path(__file__).with_name("harness.py")))
        proc = MagicMock()
        proc.stdin.drain = AsyncMock()
        proc.stdout.readline = AsyncMock(return_value=b'{"id":1,"method":"approval/request"}')
        with self.assertRaisesRegex(module["ProviderError"], "outside preview"):
            asyncio.run(module["exchange"](proc, 1, "initialize", {}))

    def test_harness_no_tools(self):
        module = runpy.run_path(str(Path(__file__).with_name("harness.py")))
        rules = {row["id"]: row for row in module["PATCH"]}
        self.assertEqual(rules["tool-registry-native"]["config"]["allow"], [])
        self.assertTrue(rules["mcp-manager"]["disabled"])
        self.assertTrue(rules["tool-registry-ptc"]["disabled"])

    def test_demo(self):
        result = worker(vendor="fake", model="demo", task="hi")
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        self.assertIn("› click", result.stdout)
        self.assertIn("dry run", result.stdout.lower())

    def test_reject_remote_plaintext(self):
        result = worker(
            vendor="openai-compatible",
            url="http://example.invalid/v1",
            model="test",
            test=True,
        )
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("HTTPS", result.stdout)

    def test_custom_endpoint(self):
        received = []

        class Handler(BaseHTTPRequestHandler):
            def log_message(self, *args):
                pass

            def do_POST(self):
                payload = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
                received.append((self.path, self.headers.get("Authorization"), payload["model"]))
                self.send_response(200)
                self.send_header("Content-Type", "text/event-stream")
                self.end_headers()
                self.wfile.write(b'data: {"choices":[{"delta":{"content":"OK"}}]}\n\ndata: [DONE]\n\n')

        with HTTPServer(("127.0.0.1", 0), Handler) as server:
            thread = threading.Thread(target=server.serve_forever, daemon=True)
            thread.start()
            try:
                result = worker(
                    vendor="openai-compatible",
                    url=f"http://127.0.0.1:{server.server_port}/custom/v1/",
                    key="desktop-test-value",
                    model="demo-vision",
                    test=True,
                )
            finally:
                server.shutdown()
                thread.join()
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        self.assertEqual(
            received,
            [
                (
                    "/custom/v1/chat/completions",
                    "Bearer desktop-test-value",
                    "demo-vision",
                )
            ],
        )
        self.assertNotIn("desktop-test-value", result.stdout + result.stderr)


if __name__ == "__main__":
    unittest.main()
