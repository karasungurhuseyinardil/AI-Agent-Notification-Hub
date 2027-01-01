# AI Task Notifier

**English** · [Türkçe](README.tr.md)

[![CI](https://github.com/karasungurhuseyinardil/AI-Agent-Notification-Hub/actions/workflows/ci.yml/badge.svg)](https://github.com/karasungurhuseyinardil/AI-Agent-Notification-Hub/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

AI coding agents such as Claude Code often work for minutes or hours. AI Task Notifier tracks each
task and alerts your phone when it finishes, fails, or needs your approval, so you don't have to
watch the terminal. You host it yourself.

![Web dashboard](docs/images/dashboard.png)

<p>
  <img src="docs/images/mobile-overview.png" width="32%" alt="Android app: overview with a 12-hour timeline">
  <img src="docs/images/mobile-tasks.png" width="32%" alt="Android app: task list">
  <img src="docs/images/mobile-task.png" width="32%" alt="Android app: details of a failed task">
</p>

<sub>Demo data. The interface is in Turkish.</sub>

## What it does

- **Automatic tracking.** Claude Code hooks open a task for every prompt and close it with the
  result, duration, changed files and token cost. Other agents can use the `atn` command line tool,
  a Python client or plain HTTP.
- **Notifications** through [ntfy](https://ntfy.sh), the Android app (Firebase), or a comment on the
  related GitHub or GitLab pull request.
- **Web dashboard** with live updates, search, success trends, the most common errors and token cost.
- **Android app** with live updates, a timeline of the last 12 hours, and an offline copy of the
  latest data.
- **VS Code extension** that shows running tasks in the editor.
- **Multiple users.** Each account sees only its own tasks, keys and channels.
- **Operations.** Prometheus metrics, a Grafana dashboard, scheduled backups and data retention.

## How it works

```mermaid
flowchart LR
    A[Claude Code hooks<br>atn CLI, HTTP] -->|API key| B[ASP.NET Core API]
    B --> C[(SQLite or<br>PostgreSQL)]
    C --> D[Outbox dispatcher]
    D --> E[ntfy]
    D --> F[Firebase]
    D --> G[GitHub, GitLab]
    F --> H[Android app]
    B -->|live stream| H
    B -->|live stream| I[Web dashboard]
```

Some decisions behind it:

- **Outbox pattern.** A notification is saved in the same transaction as the task change and sent by
  a background service with retries. A network failure delays a notification instead of losing it.
- **Data isolation in one place.** Ownership is enforced by EF Core global query filters, so a new
  query cannot forget the check.
- **Generated API types.** The web client's types come from the backend's OpenAPI document. Renaming
  a field on the server breaks the web build rather than the running page.
- **No password on the phone.** The app exchanges the password for its own limited API key, which
  can be revoked from the dashboard.

## Tech stack

| Part | Built with |
|---|---|
| Backend | C#, ASP.NET Core 9, EF Core, Clean Architecture, xUnit |
| Web | React 19, TypeScript, Vite, Tailwind CSS, TanStack Query |
| Mobile | Flutter, Riverpod, Dio, Firebase Cloud Messaging |
| Integrations | PowerShell, Bash, Python, VS Code extension |
| Delivery | Docker, GitHub Actions, Render, single-file Windows executable |

## Quick start

You need Docker.

```bash
git clone https://github.com/karasungurhuseyinardil/AI-Agent-Notification-Hub.git
cd AI-Agent-Notification-Hub
echo "POSTGRES_PASSWORD=$(openssl rand -hex 16)" > .env
docker compose up --build -d
docker compose logs api | grep KOPYALAYIN
```

On Windows, run these commands in Git Bash. The last command prints the admin password and an API key. They are
generated on the first start and logged only once. Open <http://localhost:5130> and sign in as
`admin@localhost`. To choose your own values, start from `.env.example`. Then:

1. On the **Bildirimler** (Notifications) page, add an ntfy channel with a topic name that is hard to
   guess, and subscribe to that topic in the ntfy app on your phone.
2. Create a key on the **API Anahtarları** (API Keys) page and connect Claude Code by following
   [scripts/README.md](scripts/README.md).

To run without Docker, use .NET 9 and Node.js 22: `dotnet run --project src/AiTaskNotifier.Api` in
`backend`, and `npm install` followed by `npm run dev` in `web`.

To build the Android app, see [mobile/README.md](mobile/README.md).

## Tests

```bash
cd backend && dotnet test
cd web && npm run lint && npm run build
cd mobile && flutter analyze && flutter test
python scripts/tests/hooks_test.py   # Claude Code hooks, Windows with Git Bash
```

The integration tests run the real API against a real SQLite file. CI runs all of the above and
builds the Docker image on every push.

## Documentation

The detailed documentation is in Turkish.

- [Full guide](README.tr.md)
- [Architecture](docs/ARCHITECTURE.md)
- [API reference](docs/API.md)
- [Deploying to Render and Supabase](docs/DEPLOY.md)
- [Metrics, analytics and backups](docs/METRICS.md)
- [Roadmap](docs/ROADMAP.md)

## License

[MIT](LICENSE)
