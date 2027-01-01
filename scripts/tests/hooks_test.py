"""Claude Code hook'larının uçtan uca testi: gerçek script, sahte API.

Windows ister; PowerShell 5.1 ve Git Bash sürümleri aynı senaryolardan geçer:

    python scripts/tests/hooks_test.py

Her senaryo geçici bir HOME ile çalışır, gerçek ~/.atn klasörüne dokunmaz.
"""

import json
import os
import subprocess
import sys
import tempfile
import threading
import time
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import parse_qs, urlparse

ROOT = Path(__file__).resolve().parents[2]
GIT_BASH = r"C:\Program Files\Git\bin\bash.exe"
POWERSHELL = ["powershell.exe", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File"]
HOOKS = {
    "ps1": [*POWERSHELL, "scripts/claude/atn-hook.ps1"],
    "sh": [GIT_BASH, "scripts/claude/atn-hook.sh"],
}

CREATE = "/api/tasks"
COMPLETE = "/api/tasks/new-id/complete"
STATUS = "/api/tasks/new-id/status"
TASK_NOTIFICATION = "<task-notification>\n<task-id>x</task-id>\n</task-notification>"
AGENT_MESSAGE = '<agent-message from="a1">\nbitti'

failures = []


def check(name, passed, detail=""):
    print("PASS" if passed else "FAIL", name, "" if passed else detail, flush=True)
    if not passed:
        failures.append(name)


class FakeApi:
    """Gelen POST'ları kaydeder; açılan görevleri externalId ile bulur."""

    def __init__(self, known=None, lookup_status=200, post_status=200, delay=0):
        self.calls = []
        self.post_status = post_status
        known = dict(known or {})
        api = self

        class Handler(BaseHTTPRequestHandler):
            def log_message(self, *args):
                pass

            def reply(self, status, payload):
                body = json.dumps(payload).encode()
                self.send_response(status)
                self.send_header("Content-Type", "application/json")
                self.send_header("Content-Length", str(len(body)))
                self.end_headers()
                self.wfile.write(body)

            def do_GET(self):
                external_id = parse_qs(urlparse(self.path).query).get("externalId", [""])[0]
                task_id = known.get(external_id)
                self.reply(lookup_status, {"items": [{"id": task_id}] if task_id else []})

            def do_POST(self):
                raw = self.rfile.read(int(self.headers["Content-Length"]))
                time.sleep(delay)
                if api.post_status != 200:
                    self.reply(api.post_status, {})
                    return
                try:
                    api.calls.append((self.path, json.loads(raw)))
                except ValueError:
                    api.calls.append((self.path, None))
                    self.reply(400, {})
                    return
                if self.path == CREATE:
                    known[api.calls[-1][1]["externalId"]] = "new-id"
                # İç içe id: hook üst düzeydekini okumalı, geçmiş kaydınınkini değil.
                self.reply(200, {"id": "new-id", "statusHistory": [{"id": "wrong-id"}]})

        self.server = ThreadingHTTPServer(("127.0.0.1", 0), Handler)
        threading.Thread(target=self.server.serve_forever, daemon=True).start()

    @property
    def paths(self):
        return [path for path, _ in self.calls]


class Sandbox:
    """Kendi HOME klasörü ve kendi sahte API'si olan tek bir hook kurulumu."""

    def __init__(self, kind=None, inline=True, **api_options):
        self.kind = kind
        self.inline = inline
        self.api = FakeApi(**api_options)
        self.home = Path(tempfile.mkdtemp(prefix="atn-hook-"))
        self.state = self.home / ".atn" / "state"
        self.queue = self.home / ".atn" / "queue"
        self.state.mkdir(parents=True)
        self.queue.mkdir()

    @property
    def env(self):
        drive, path = os.path.splitdrive(str(self.home))
        inherited = {key: value for key, value in os.environ.items() if not key.startswith("ATN_")}
        return {
            **inherited,
            "HOME": str(self.home),
            "USERPROFILE": str(self.home),
            "HOMEDRIVE": drive,
            "HOMEPATH": path,
            # Sahte ev dizininde PowerShell önbelleğini çalışma klasörüne, yani depoya yazıyor.
            "PSModuleAnalysisCachePath": str(self.home / "module-cache"),
            "ATN_URL": f"http://127.0.0.1:{self.api.server.server_port}",
            "ATN_KEY": "test",
            **({"ATN_INLINE": "1"} if self.inline else {}),
        }

    def fire(self, event, **fields):
        payload = {"hook_event_name": event, "session_id": "s", "cwd": str(self.home), **fields}
        result = subprocess.run(
            HOOKS[self.kind],
            input=json.dumps(payload, ensure_ascii=False).encode(),
            env=self.env,
            cwd=ROOT,
            capture_output=True,
            timeout=90,
        )
        check(f"{self.kind} {event} hatasız çıkar", result.returncode == 0 and not result.stderr, result.stderr[:300])

    def prompt(self, text):
        self.fire("UserPromptSubmit", prompt=text)

    def enqueue_completion(self, external_id):
        path = f"/api/tasks/{{{{ext:{external_id}}}}}/complete"
        if self.kind == "sh":
            (self.queue / "1.req").write_bytes(f'{path}\n{{"success":true}}'.encode())
        else:
            entry = {"method": "Post", "path": path, "body": {"success": True}}
            (self.queue / "1.json").write_text(json.dumps(entry), encoding="utf-8")

    def queued(self):
        return [item for item in self.queue.iterdir() if item.suffix in (".req", ".json")]

    def state_files(self):
        return sorted(item.name for item in self.state.iterdir())


def test_queue(kind):
    """Kuyruktaki kapatma isteği görevi bulunca gider, görev yoksa düşer, arama hatasında bekler."""
    cases = [
        ("kuyruk görevin gerçek kimliğine gider", {"known": {"X": "real-id"}}, True, 0),
        ("kuyruk olmayan görevi düşürür", {}, False, 0),
        ("kuyruk arama hatasında bekler", {"lookup_status": 503}, False, 1),
    ]
    for name, options, sent, left in cases:
        box = Sandbox(kind, **options)
        box.enqueue_completion("X")
        box.fire("Other")
        delivered = "/api/tasks/real-id/complete" in box.api.paths
        check(f"{kind} {name}", delivered == sent and len(box.queued()) == left, (box.api.calls, box.queued()))


def test_prompt_text(kind):
    """Türkçe harf, tırnak, ters bölü ve satır sonları API'ye bozulmadan ulaşır."""
    text = 'görevi düzelt, "şunu" yap\nikinci\tsatır \\ C:\\x & son'
    box = Sandbox(kind)
    box.prompt(text)
    body = box.api.calls[-1][1] if box.api.calls else None
    check(f"{kind} istem metni bozulmaz", bool(body) and body.get("description") == text, box.api.calls)

    box.fire("Stop")
    check(f"{kind} bitiş görevin kendi kimliğine gider", box.api.paths == [CREATE, COMPLETE], box.api.calls)


def test_background_turns(kind):
    """Claude Code'un kendi gönderdiği istemler görev açmaz, açık görevi kapatmaz."""
    box = Sandbox(kind)
    for text in (TASK_NOTIFICATION, AGENT_MESSAGE):
        box.prompt(text)
        box.fire("Stop")
    check(f"{kind} arka plan turu sessiz", not box.api.calls and not box.state_files(), box.api.calls)

    box.prompt(TASK_NOTIFICATION)
    box.fire("Notification", message="izin")
    box.fire("Stop")
    after_create = [path for path in box.api.paths if path != CREATE]
    check(f"{kind} arka planda izin isteği bildirilir", after_create == [STATUS, COMPLETE], box.api.calls)

    box = Sandbox(kind)
    box.prompt("gerçek istem")
    box.prompt(TASK_NOTIFICATION)
    check(f"{kind} açık görev korunur", box.api.paths == [CREATE], box.api.calls)
    box.fire("Stop")
    check(f"{kind} açık görev Stop ile kapanır", box.api.paths == [CREATE, COMPLETE], box.api.calls)

    box = Sandbox(kind)
    box.prompt(TASK_NOTIFICATION)
    box.prompt('şu ne: <agent-message from="a">')
    box.fire("Stop")
    check(f"{kind} sonraki gerçek istem görev açar", box.api.paths == [CREATE, COMPLETE], box.api.calls)


def test_failures_and_interrupts(kind):
    """API hatası görevi hatalı kapatır; kesinti olayı görevi bir kez kapatır."""
    box = Sandbox(kind)
    box.prompt("istem")
    box.fire("StopFailure", error="rate_limit", last_assistant_message='API Error: "limit" doldu')
    path, body = box.api.calls[-1]
    passed = path == COMPLETE and body["success"] is False
    passed = passed and body["errorMessage"] == 'Claude API hatası (rate_limit): API Error: "limit" doldu'
    check(f"{kind} API hatası görevi hatalı kapatır", passed, box.api.calls)
    check(f"{kind} görevin zaman sınırı var", box.api.calls[0][1]["timeoutMinutes"] == 720, box.api.calls[0])
    box.fire("Stop")
    check(f"{kind} hatadan sonra devam eden tur sessiz", box.api.paths == [CREATE, COMPLETE], box.api.calls)

    box = Sandbox(kind)
    box.prompt("istem")
    box.fire("Interrupt", source="user", reason="stop", via="client")
    box.fire("UserInterrupt")
    body = box.api.calls[-1][1]
    passed = box.api.paths == [CREATE, COMPLETE] and body["success"] and body["interruptedByUser"]
    check(f"{kind} kesinti görevi bir kez kapatır", passed, box.api.calls)


def wait_for(condition, seconds=30):
    deadline = time.time() + seconds
    while time.time() < deadline and not condition():
        time.sleep(0.1)
    return condition()


def test_outage(kind):
    """Sunucu yokken olaylar birikir; dönünce sırayla ve gerçekleştikleri zamanla gider."""
    box = Sandbox(kind, post_status=503)
    box.prompt("istem")
    box.fire("Notification", message="izin")
    time.sleep(2)
    box.fire("Stop")
    check(f"{kind} sunucu yokken kayıt düşmez", len(box.queued()) == 3, box.queued())

    box.api.post_status = 200
    box.fire("Other")
    moments = [datetime.fromisoformat(body["occurredAt"].replace("Z", "+00:00")) for _, body in box.api.calls]
    passed = box.api.paths == [CREATE, STATUS, COMPLETE] and not box.queued()
    passed = passed and moments == sorted(moments) and (moments[2] - moments[0]).total_seconds() >= 2
    check(f"{kind} birikenler sırayla ve kendi zamanıyla gider", passed, box.api.calls)


def test_background_sender(kind):
    """Hook yavaş sunucuyu beklemez; aynı anda çalışan olaylar her kaydı bir kez yollar."""
    box = Sandbox(kind, inline=False, delay=3)
    box.prompt("istem")
    check(f"{kind} hook ağı beklemez", not box.api.calls, box.api.calls)

    box.fire("Notification", message="izin")
    box.fire("Stop")
    wait_for(lambda: len(box.api.calls) >= 3 and not box.queued())
    time.sleep(1)  # ikinci gönderici kopya yollayacaksa bu sürede görünür
    check(f"{kind} tek gönderici sırayla yollar", box.api.paths == [CREATE, STATUS, COMPLETE], box.api.calls)


def test_async_order(kind):
    """Stop, istemin olayı bitmeden başlasa da aynı görevi kapatır."""
    box = Sandbox(kind)
    lock = box.home / ".atn" / "hook.lock"
    with ThreadPoolExecutor(max_workers=2) as pool:
        prompt = pool.submit(box.prompt, "istem")
        wait_for(lock.exists)
        pool.submit(box.fire, "Stop").result()
        prompt.result()
    box.fire("Other")
    check(f"{kind} eşzamanlı olaylar sırayı bozmaz", box.api.paths == [CREATE, COMPLETE], box.api.calls)


def test_watcher(_):
    """Gözcü iki gerçek kesinti biçimini yakalar, metnin içinde geçen sahtesini yakalamaz."""
    box = Sandbox()
    project = box.home / "projects" / "x"
    project.mkdir(parents=True)
    lines = {
        "plain": "[Request interrupted by user]",
        "tool": "[Request interrupted by user for tool use]\n",
        "fake": "metin [Request interrupted by user for tool use] iste",
    }
    for session, text in lines.items():
        state = {"taskId": f"id-{session}", "externalId": "e", "usageLine": 0}
        (box.state / f"claude-{session}.task").write_text(json.dumps(state), encoding="utf-8")
        entry = {
            "type": "user",
            "message": {"role": "user", "content": [{"type": "text", "text": text}]},
            "sessionId": session,
            "cwd": str(box.home),
        }
        line = json.dumps(entry, separators=(",", ":")) + "\n"
        (project / f"{session}.jsonl").write_text(line, encoding="utf-8")

    command = [*POWERSHELL, "scripts/claude/atn-watch.ps1", "-ProjectsRoot", str(project.parent), "-ReplayExisting"]
    watcher = subprocess.Popen(
        command, env=box.env, cwd=ROOT, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL
    )
    try:
        deadline = time.time() + 60
        while time.time() < deadline and len(box.api.calls) < 2:
            time.sleep(0.5)
        time.sleep(4)  # sahte satır yanlışlıkla işlenecekse bu sürede görünür
    finally:
        watcher.kill()

    expected = ["/api/tasks/id-plain/complete", "/api/tasks/id-tool/complete"]
    check("gözcü yalnızca gerçek kesintileri bildirir", sorted(box.api.paths) == expected, box.api.calls)


TESTS = (
    test_queue,
    test_prompt_text,
    test_background_turns,
    test_failures_and_interrupts,
    test_outage,
    test_background_sender,
    test_async_order,
)


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    jobs = [(test, kind) for test in TESTS for kind in HOOKS]
    jobs.append((test_watcher, None))

    with ThreadPoolExecutor(max_workers=4) as pool:
        for future in [pool.submit(test, kind) for test, kind in jobs]:
            future.result()

    print(f"\n{len(failures)} hata" if failures else "\nHepsi geçti")
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
