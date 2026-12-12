"""Launch the Store client with a private, per-process Chromium pipe.

The Windows inherited-handle transport follows the MIT-licensed Sunroom implementation
(https://github.com/sunmy0619/codex-sunroom-theme/blob/main/transport.py).
"""
import base64
import ctypes
from contextlib import contextmanager
import json
import msvcrt
import os
from pathlib import Path
import queue
import re
import subprocess
import sys
import threading
import time
from urllib.parse import urlsplit

SOURCE = Path(__file__).resolve().parent
DEFAULT = SOURCE.parent / "assets" / "intro-eye.png"
CONFIG = Path(os.environ["LOCALAPPDATA"]) / "CodexDragonBackdrop" / "chat-wallpaper.json"
LAYOUT = CONFIG.with_name("chat-wallpaper-layout.json")
MAX_IMAGE = 12 * 1024 * 1024


class Pipe:
    def __init__(self, executable, test_profile=None):
        self.sequence = 0
        self.replies = queue.Queue()
        read_browser, write_host = os.pipe()
        read_host, write_browser = os.pipe()
        try:
            handles = [msvcrt.get_osfhandle(fd) for fd in (read_browser, write_browser)]
            for fd in (read_browser, write_browser):
                os.set_inheritable(fd, True)
            args = [
                executable, "--remote-debugging-pipe",
                "--remote-debugging-io-pipes=" + ",".join(map(str, handles)),
            ]
            startup = subprocess.STARTUPINFO()
            startup.lpAttributeList = {"handle_list": handles}
            env = None
            if test_profile:
                profile = test_profile / "profile"
                env = {key: value for key, value in os.environ.items()
                       if not key.upper().startswith(("CODEX_", "OPENAI_", "ELECTRON_"))}
                env.update(CODEX_ELECTRON_USER_DATA_PATH=str(profile),
                           CODEX_HOME=str(test_profile / "home"))
                args.append("--user-data-dir=" + str(profile))
                startup.dwFlags |= subprocess.STARTF_USESHOWWINDOW
                startup.wShowWindow = subprocess.SW_HIDE
            self.process = subprocess.Popen(
                args, cwd=Path(executable).parent, startupinfo=startup, env=env,
                stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
            )
        except BaseException:
            os.close(write_host)
            os.close(read_host)
            raise
        finally:
            os.close(read_browser)
            os.close(write_browser)
        self.writer = write_host
        self.reader = threading.Thread(target=self.read, args=(read_host,), daemon=True)
        self.reader.start()

    def read(self, fd):
        buffer = b""
        try:
            while chunk := os.read(fd, 65536):
                *messages, buffer = (buffer + chunk).split(b"\0")
                for item in messages:
                    reply = json.loads(item)
                    if "id" in reply:
                        self.replies.put(reply)
        except (OSError, ValueError):
            pass
        finally:
            os.close(fd)
            self.replies.put(None)

    def call(self, method, params=None, session=None, timeout=5):
        self.sequence += 1
        message = dict(id=self.sequence, method=method, params=params or {})
        if session:
            message["sessionId"] = session
        pending = memoryview(json.dumps(message, separators=(",", ":")).encode() + b"\0")
        while pending:
            pending = pending[os.write(self.writer, pending):]
        deadline = time.monotonic() + timeout
        while True:
            response = self.replies.get(timeout=max(0, deadline - time.monotonic()))
            if response is None:
                raise EOFError("Chromium pipe closed")
            if response["id"] != self.sequence:
                continue
            if "error" in response:
                raise RuntimeError(method + " failed")
            return response["result"]

    def close(self):
        os.close(self.writer)
        self.reader.join(timeout=1)


def installed_client():
    probe = r"""
$ErrorActionPreference='Stop'
$pkg=Get-AppxPackage -Name OpenAI.Codex
if ($pkg.SignatureKind -ne 'Store' -or $pkg.PackageFamilyName -ne 'OpenAI.Codex_2p2nqsd0c76g0') { throw 'store package unavailable' }
$exe=Join-Path $pkg.InstallLocation 'app\ChatGPT.exe'
if (!(Test-Path -LiteralPath $exe -PathType Leaf)) { throw 'executable unavailable' }
$running=@(Get-Process ChatGPT -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }).Count
[Console]::OutputEncoding=New-Object System.Text.UTF8Encoding($false)
@{exe=$exe;running=$running} | ConvertTo-Json -Compress
"""
    shell = Path(os.environ["SystemRoot"]) / "System32/WindowsPowerShell/v1.0/powershell.exe"
    return json.loads(subprocess.check_output(
        [str(shell), "-NoProfile", "-NonInteractive", "-Command", probe],
        creationflags=subprocess.CREATE_NO_WINDOW, stderr=subprocess.DEVNULL, timeout=15,
    ).decode("utf-8-sig"))


def picture(values, default_strength):
    enabled = bool(values.get("Enabled", True))
    strength = max(0, min(100, int(values.get("Strength", default_strength))))
    blur = max(0, min(16, int(values.get("Blur", 2))))
    path = Path(values.get("Image") or DEFAULT)
    fit = "contain" if values.get("Contain") else "cover"
    x = max(0, min(100, int(values.get("CropX", 50))))
    y = max(0, min(100, int(values.get("CropY", 50))))
    zoom = max(100, min(250, int(values.get("Zoom", 100))))
    fade_mode = values.get("FadeMode", "native")
    fade_color = values.get("FadeColor") or ""
    if fade_mode not in ("native", "auto", "custom"):
        fade_mode = "native"
    if not isinstance(fade_color, str) or not re.fullmatch(r"#[0-9a-fA-F]{6}", fade_color):
        fade_color = "#EFE7FF"
    try:
        stamp = path.stat().st_mtime_ns if enabled and strength else None
    except OSError:
        path = DEFAULT
        stamp = path.stat().st_mtime_ns
    return enabled and strength > 0, strength, blur, path, fit, stamp, x, y, zoom, fade_mode, fade_color


def settings():
    values = json.loads(CONFIG.read_text("utf-8-sig")) if CONFIG.is_file() else {}
    mode = values.get("SidebarMode", "off")
    sidebar = picture(values.get("Sidebar") or {}, 18) if mode == "independent" else None
    return mode, picture(values, 28), sidebar


def payload(options):
    enabled, strength, blur, path, fit, _, x, y, zoom, fade_mode, fade_color = options
    value = dict(enabled=enabled, strength=strength, blur=blur, fit=fit, data="", x=x, y=y, zoom=zoom,
                 fadeMode=fade_mode, fadeColor=fade_color)
    if not enabled:
        return value
    with path.open("rb") as file:
        image = file.read(MAX_IMAGE + 1)
    if not image or len(image) > MAX_IMAGE:
        raise ValueError("image size")
    if image.startswith(b"\x89PNG\r\n\x1a\n"):
        kind = "png"
    elif image.startswith(b"\xff\xd8\xff"):
        kind = "jpeg"
    else:
        raise ValueError("image format")
    value["data"] = f"data:image/{kind};base64," + base64.b64encode(image).decode("ascii")
    return value


def render_settings(options):
    mode, chat, sidebar = options

    def read(picture_options):
        if picture_options is None:
            return None
        try:
            return payload(picture_options)
        except (OSError, ValueError):
            return dict(enabled=False, data="", strength=0, blur=0, fit="cover")

    return dict(mode=mode, chat=read(chat), sidebar=read(sidebar))


def evaluate(pipe, session, context, expression):
    result = pipe.call("Runtime.evaluate", dict(
        expression=expression, contextId=context, awaitPromise=True, returnByValue=True,
    ), session, timeout=10)
    if "exceptionDetails" in result:
        raise RuntimeError("rendering expression failed")
    return result["result"].get("value")


def page_targets(pipe):
    for target in pipe.call("Target.getTargets")["targetInfos"]:
        address = urlsplit(target["url"])
        if target["type"] == "page" and address.scheme == "app" and address.netloc == "-" \
                and address.path == "/index.html":
            yield target["targetId"]


def context_for(pipe, session):
    frame = pipe.call("Page.getFrameTree", session=session)["frameTree"]["frame"]
    address = urlsplit(frame["url"])
    if (address.scheme, address.netloc, address.path) != ("app", "-", "/index.html"):
        return None
    return pipe.call("Page.createIsolatedWorld", dict(
        frameId=frame["id"], worldName="CodexDragon.ChatWallpaper",
    ), session)["executionContextId"]


def apply(pipe, session, context, code, value):
    return evaluate(pipe, session, context, "(" + code + ")(" + json.dumps(value) + ")")


def watch(pipe, code):
    sessions = {}
    last = None
    last_layout = None
    attempts = time.monotonic() + 25
    found_page = False
    while pipe.process.poll() is None:
        try:
            options = settings()
            if options != last:
                value = render_settings(options)
                last = options
                revision = time.monotonic_ns()
        except (OSError, ValueError, TypeError):
            if last is None:
                options = ("off", picture({}, 28), None)
                value = render_settings(options)
                last = options
                revision = time.monotonic_ns()
        targets = set(page_targets(pipe))
        found_page |= bool(targets)
        for target in set(sessions) - targets:
            sessions.pop(target)
        frame_layouts = []
        for target in targets:
            try:
                if target not in sessions:
                    session = pipe.call("Target.attachToTarget", dict(targetId=target, flatten=True))["sessionId"]
                    sessions[target] = (session, None, None)
                session, current, applied = sessions[target]
                context = context_for(pipe, session)
                if context and (context, revision) != (current, applied):
                    result = apply(pipe, session, context, code, value)
                    if not isinstance(result, dict):
                        continue
                    sessions[target] = (session, context, revision)
                if context:
                    metrics = evaluate(pipe, session, context,
                        "globalThis.__codexDragonWallpaper?.layout?.() ?? null")
                    if isinstance(metrics, dict) and metrics.get("ChatWidth", 0) >= 240:
                        frame_layouts.append(metrics)
            except RuntimeError:
                sessions.pop(target, None)
        if frame_layouts:
            metrics = max(frame_layouts, key=lambda item: item["SharedWidth"] * item["SharedHeight"])
            if metrics != last_layout:
                try:
                    LAYOUT.parent.mkdir(parents=True, exist_ok=True)
                    pending = LAYOUT.with_suffix(".tmp")
                    pending.write_text(json.dumps(metrics), encoding="utf-8")
                    pending.replace(LAYOUT)
                    last_layout = metrics
                except OSError:
                    pass
        if not found_page and time.monotonic() >= attempts:
            raise RuntimeError("Codex page unavailable")
        time.sleep(.55)


def alert(text):
    ctypes.windll.user32.MessageBoxW(None, text, "Codex 龙娘 · 聊天背景试用", 0x40)


@contextmanager
def single_launcher():
    kernel = ctypes.WinDLL("kernel32", use_last_error=True)
    kernel.CreateMutexW.restype = ctypes.c_void_p
    kernel.CloseHandle.argtypes = [ctypes.c_void_p]
    mutex = kernel.CreateMutexW(None, False, "Local\\CodexDragon.ChatWallpaper")
    if not mutex:
        raise OSError("launch lock")
    existed = ctypes.get_last_error() == 183
    try:
        yield not existed
    finally:
        kernel.CloseHandle(mutex)


def main():
    with single_launcher() as acquired:
        if not acquired:
            alert("带背景的 Codex 已在运行。可以从龙娘托盘直接调整当前背景。")
            return
        try:
            spec = installed_client()
            if spec["running"]:
                alert("请保存工作，从 GPT 自带托盘菜单完整退出 Codex，再从这里打开。现有窗口不会被强制关闭。")
                return
            code = (SOURCE / "chat-wallpaper.js").read_text("utf-8-sig")
            pipe = Pipe(spec["exe"])
            try:
                watch(pipe, code)
            finally:
                pipe.close()
                LAYOUT.unlink(missing_ok=True)
        except (OSError, ValueError, RuntimeError, EOFError, queue.Empty, subprocess.SubprocessError):
            alert("聊天背景没有接入。可直接使用已打开的 Codex，或完全退出后从原入口重新打开。")


if __name__ == "__main__":
    main()
