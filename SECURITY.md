# Security Policy

## Supported Versions

| Version | Supported |
| --- | --- |
| `1.0.x` | Yes |
| `< 1.0` | No |

## Security Boundaries

TypeTray is engineered for local, zero-network execution:
- **Zero Network & Zero Telemetry**: No sockets, HTTP calls, or external runtime dependencies.
- **Scoped Hook Lifetime**: The low-level mouse hook (`WH_MOUSE_LL`) and global stop hotkey (`Ctrl+Alt+F10`) are registered only while armed or typing and immediately unhooked on completion, focus change, or cancellation.
- **UIPI Respect**: Runs as `asInvoker` by default and never attempts privilege escalation.

## Reporting a Vulnerability

Please **do not** open a public issue for security vulnerabilities. Report them privately via GitHub Security Advisories or by emailing **`cj698221@gmail.com`** with Windows version, reproduction steps, and expected vs. actual behavior.
