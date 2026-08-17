"""AI Task Notifier — bağımlılıksız Python istemcisi.

OpenAI Agents SDK, Google Gemini SDK, LangChain ya da kendi yazdığınız döngü: hepsi aynı
üç şeyi yapar — iş başlar, sürer, biter. Bu modül o üçünü göreve çevirir.

Yalnızca standart kütüphane kullanır (``urllib``). Ajan çerçevesine bağımlılık eklemek,
kütüphane sürümü çakışmasını ATN'ye taşımak olurdu.

Kurulum yok, dosyayı kopyalayın:

    from atn import task

    with task("Rapor üret", project="analytics") as run:
        response = client.responses.create(model="gpt-5", input=prompt)
        run.tokens_from_openai(response)

Görev, blok bittiğinde başarıyla kapanır. Hata fırlarsa görev ``Failed`` olur ve hata
mesajı bildirimde görünür — ``except`` yazmanız gerekmez.

Yapılandırma ortam değişkenlerinden okunur:

    ATN_URL   varsayılan http://localhost:5130
    ATN_KEY   API anahtarı (zorunlu; yoksa modül sessizce devre dışı kalır)
"""

from __future__ import annotations

import json
import os
import socket
import subprocess
import sys
import urllib.error
import urllib.request
from contextlib import contextmanager
from typing import Any, Iterator

__all__ = ["AtnClient", "TaskRun", "task"]

DEFAULT_URL = "http://localhost:5130"
DEFAULT_TIMEOUT = 10.0


class AtnClient:
    """API ile konuşan ince katman.

    Hiçbir çağrısı istisna fırlatmaz. Bildirim altyapısının çökmesi asıl işi durdurmamalı:
    ATN kapalıyken agent çalışmaya devam eder, yalnızca bildirim düşmez.
    """

    def __init__(
        self,
        url: str | None = None,
        api_key: str | None = None,
        timeout: float = DEFAULT_TIMEOUT,
    ) -> None:
        self.url = (url or os.environ.get("ATN_URL") or DEFAULT_URL).rstrip("/")
        self.api_key = api_key or os.environ.get("ATN_KEY") or ""
        self.timeout = timeout

    @property
    def enabled(self) -> bool:
        """Anahtar tanımlı mı. Değilse tüm çağrılar sessizce atlanır."""
        return bool(self.api_key)

    def post(self, path: str, body: dict[str, Any]) -> dict[str, Any] | None:
        """Gövdeyi gönderir; hata durumunda ``None`` döner."""
        if not self.enabled:
            return None

        payload = json.dumps(body, ensure_ascii=False).encode("utf-8")
        request = urllib.request.Request(
            f"{self.url}{path}",
            data=payload,
            method="POST",
            headers={
                "Content-Type": "application/json; charset=utf-8",
                "X-Api-Key": self.api_key,
            },
        )

        try:
            with urllib.request.urlopen(request, timeout=self.timeout) as response:
                raw = response.read().decode("utf-8")
                return json.loads(raw) if raw else {}
        except (urllib.error.URLError, TimeoutError, json.JSONDecodeError, OSError) as error:
            # Sessizlik bilinçli: bildirim altyapısı asıl işi durdurmamalı. Ama sessizlik
            # yanlış anahtarı ve geçersiz alanı da gizler; ATN_DEBUG=1 nedeni yazdırır.
            if os.environ.get("ATN_DEBUG"):
                detail = ""
                if isinstance(error, urllib.error.HTTPError):
                    detail = f" — {error.read().decode('utf-8', 'replace')[:300]}"

                print(f"[atn] {path} başarısız: {error}{detail}", file=sys.stderr)

            return None


class TaskRun:
    """Açık bir görev. ``task()`` bağlam yöneticisi üretir."""

    def __init__(self, client: AtnClient, task_id: str | None) -> None:
        self._client = client
        self.id = task_id
        self._tokens = {
            "inputTokens": 0,
            "outputTokens": 0,
            "cacheCreationTokens": 0,
            "cacheReadTokens": 0,
        }
        self._model: str | None = None

    def status(self, status: str, message: str | None = None, notify: bool = False) -> None:
        """Ara durum bildirir (``Running``, ``BuildRunning``, ``TestsRunning``, ``Waiting``).

        ``notify=True`` telefonu titretir; ``Waiting`` dışında genelde gereksizdir.
        """
        if self.id:
            self._client.post(
                f"/api/tasks/{self.id}/status",
                {"status": status, "message": message, "notify": notify},
            )

    def log(self, message: str, level: str = "Information") -> None:
        """Göreve log satırı ekler; panelde görev ayrıntısında okunur."""
        if self.id:
            self._client.post(f"/api/tasks/{self.id}/logs", {"level": level, "message": message})

    def add_tokens(
        self,
        model: str | None = None,
        input_tokens: int = 0,
        output_tokens: int = 0,
        cache_creation_tokens: int = 0,
        cache_read_tokens: int = 0,
    ) -> None:
        """Token sayaçlarını biriktirir. Bitişte tek seferde gönderilir."""
        self._tokens["inputTokens"] += int(input_tokens or 0)
        self._tokens["outputTokens"] += int(output_tokens or 0)
        self._tokens["cacheCreationTokens"] += int(cache_creation_tokens or 0)
        self._tokens["cacheReadTokens"] += int(cache_read_tokens or 0)

        if model:
            self._model = model

    def tokens_from_openai(self, response: Any) -> None:
        """OpenAI yanıtından tüketimi okur (Responses ve Chat Completions).

        Önbellek kalemi ``prompt_tokens_details.cached_tokens`` altında geliyor; okunmazsa
        maliyet olduğundan yüksek raporlanır (önbellekten okunan token ucuzdur).
        """
        usage = getattr(response, "usage", None)
        if usage is None:
            return

        cached = 0
        details = getattr(usage, "prompt_tokens_details", None) or getattr(
            usage, "input_tokens_details", None
        )
        if details is not None:
            cached = int(getattr(details, "cached_tokens", 0) or 0)

        self.add_tokens(
            model=getattr(response, "model", None),
            # Responses API input/output, Chat Completions prompt/completion diyor.
            input_tokens=int(
                getattr(usage, "input_tokens", None) or getattr(usage, "prompt_tokens", 0) or 0
            )
            - cached,
            output_tokens=int(
                getattr(usage, "output_tokens", None)
                or getattr(usage, "completion_tokens", 0)
                or 0
            ),
            cache_read_tokens=cached,
        )

    def tokens_from_gemini(self, response: Any) -> None:
        """Gemini yanıtından tüketimi okur (``usage_metadata``)."""
        usage = getattr(response, "usage_metadata", None)
        if usage is None:
            return

        cached = int(getattr(usage, "cached_content_token_count", 0) or 0)

        self.add_tokens(
            model=getattr(response, "model_version", None),
            input_tokens=int(getattr(usage, "prompt_token_count", 0) or 0) - cached,
            output_tokens=int(getattr(usage, "candidates_token_count", 0) or 0),
            cache_read_tokens=cached,
        )

    def complete(self, success: bool = True, summary: str | None = None, error: str | None = None) -> None:
        """Görevi kapatır ve bildirimi tetikler."""
        if not self.id:
            return

        body: dict[str, Any] = {"success": success, **self._tokens}

        if summary:
            body["summary"] = summary
        if error:
            body["errorMessage"] = error
        if self._model:
            body["aiModel"] = self._model

        self._client.post(f"/api/tasks/{self.id}/complete", body)
        self.id = None


def _git(directory: str, *args: str) -> str | None:
    """Git çıktısını döner; depo değilse ya da git yoksa ``None``."""
    try:
        result = subprocess.run(
            ["git", *args],
            cwd=directory,
            capture_output=True,
            text=True,
            timeout=5,
            check=False,
        )
    except (OSError, subprocess.SubprocessError):
        return None

    value = result.stdout.strip()
    return value if result.returncode == 0 and value else None


def _git_context(directory: str) -> dict[str, Any]:
    """Proje, dal, commit ve uzak adres. Panelde commit bağlantısı buradan kuruluyor."""
    root = _git(directory, "rev-parse", "--show-toplevel")
    if not root:
        return {}

    context: dict[str, Any] = {"project": os.path.basename(root)}

    branch = _git(directory, "rev-parse", "--abbrev-ref", "HEAD")
    commit = _git(directory, "rev-parse", "HEAD")
    remote = _git(directory, "remote", "get-url", "origin")

    if branch:
        context["branch"] = branch
    if commit:
        context["commitSha"] = commit
    if remote:
        context["metadata"] = {"repositoryUrl": remote}

    return context


@contextmanager
def task(
    title: str,
    *,
    kind: str = "Other",
    project: str | None = None,
    agent_name: str = "python",
    external_id: str | None = None,
    notify_start: bool = False,
    timeout_minutes: int | None = None,
    client: AtnClient | None = None,
    directory: str | None = None,
) -> Iterator[TaskRun]:
    """Bloğu bir göreve bağlar: girişte açar, çıkışta kapatır.

    İstisna fırlarsa görev ``Failed`` olarak kapanır ve istisna yeniden fırlatılır — hata
    yutulmaz, yalnızca raporlanır.
    """
    connection = client or AtnClient()
    workdir = directory or os.getcwd()

    body: dict[str, Any] = {
        "title": title,
        "kind": kind,
        "agentName": agent_name,
        "machineName": socket.gethostname(),
        "notify": notify_start,
        **_git_context(workdir),
    }

    if project:
        body["project"] = project
    if external_id:
        body["externalId"] = external_id
    if timeout_minutes is not None:
        body["timeoutMinutes"] = timeout_minutes

    created = connection.post("/api/tasks", body)
    run = TaskRun(connection, (created or {}).get("id"))

    try:
        yield run
    except BaseException as error:  # noqa: BLE001 - hata raporlanıp yeniden fırlatılıyor
        run.complete(success=False, error=f"{type(error).__name__}: {error}")
        raise
    else:
        run.complete(success=True)
