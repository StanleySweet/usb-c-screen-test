# Repository Guidelines

## Project Structure & Module Organization
This repository is currently minimal and does not yet contain application code, tests, or assets. As files are added, keep the layout predictable:

- `src/` for application code
- `tests/` for automated tests
- `assets/` for static files such as images or sample data
- `docs/` for design notes or setup documentation

Prefer small, focused modules. Name files after their primary responsibility, for example `src/display_probe.py` or `src/usb_monitor.ts`.

## Build, Test, and Development Commands
There are no build or test scripts checked in yet. When tooling is introduced, expose the common workflows through documented commands and keep them stable.

Examples to add once the stack is chosen:

- `npm install` to install JavaScript dependencies
- `npm test` to run the test suite
- `python -m pytest` to run Python tests
- `make lint` to run formatting and lint checks

Document any new command in this file and, if applicable, in the project README.

## Coding Style & Naming Conventions
Use consistent formatting and automate it with project tooling as soon as possible. Default conventions:

- 4 spaces for Python, 2 spaces for JavaScript/TypeScript/JSON/YAML
- `snake_case` for Python files and functions
- `camelCase` for JavaScript/TypeScript variables and functions
- `PascalCase` for classes and React components

Prefer descriptive names over abbreviations. Keep functions short and modules cohesive.

## Testing Guidelines
Place tests under `tests/` and mirror the source layout where practical. Use names that make intent obvious, such as `tests/test_display_probe.py` or `tests/display-probe.test.ts`.

Add tests alongside new features or bug fixes. Favor fast, repeatable tests over manual verification.

## Commit & Pull Request Guidelines
Git history is not available in this workspace, so no repository-specific commit convention can be inferred yet. Use short, imperative commit messages such as `Add USB-C detection stub`.

Pull requests should include:

- a clear summary of the change
- any setup or verification steps
- linked issue or task reference when available
- screenshots or logs for UI or hardware-facing changes

## Configuration & Security Tips
Do not commit secrets, device-specific credentials, or machine-local configuration. Keep environment-specific values in ignored local files such as `.env.local` once the project introduces them.
