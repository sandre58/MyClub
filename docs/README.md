# Documentation

Contributor-facing documentation for **MyClub**. Product vision, detailed architecture, and decisions live in **Notion**. This folder keeps Git-side pointers and developer guides.

| Document | Description |
| :------- | :---------- |
| [Guides](guides/README.md) | Developer guides (growing with the codebase) |
| [Getting started](guides/getting-started.md) | From a clone to the running application with sample data |
| [Architecture](architecture.md) | Projects, dependencies and the path of a request |
| [Troubleshooting](guides/troubleshooting.md) | Common local failures and their fixes |
| [Seed catalog](guides/seed-catalog.md) | DevRunner templates and scenarios |
| [Local persistence](guides/local-persistence.md) | PostgreSQL 18 via Docker Compose, secrets, migrations, Compose vs Testcontainers |
| [HTTP API contract](guides/http-api-contract.md) | Phase 12.8 Host JSON conventions (string enums, named DTOs, ProblemDetails) |
| [Host exposure](guides/host-exposure.md) | Host listen URLs and local-only assumptions |
| [Media](guides/media.md) | Transverse Media capability (storage and `/api/media` endpoints) |
| [Cup structure forms](guides/cup-structure-forms.md) | The three persisted shapes of a Cup phase |
| [Critical paths](audit/critical-paths.md) | Coverage snapshot of the critical scenarios, E2E layers |
| [Design system split](audit/design-system-split.md) | What belongs to the core and to the Play'Up layers |
| [Structure lifecycle](design/structure-lifecycle/) | Design contracts and recipe protocols for the Structure lifecycle |

## Canonical sources

- **Code / CI / releases:** this GitHub repository
- **Tasks / bugs:** [GitHub Issues](https://github.com/sandre58/MyClub/issues) and GitHub Project [MyClub](https://github.com/users/sandre58/projects/9) (#9) — see [CONTRIBUTING.md](../CONTRIBUTING.md) and `.cursor/rules/documentation.mdc`
- **Vision / products / architecture / decisions:** Notion project *MyClub*
- **Play'Up technical reference:** Notion *Architecture technique*
- **Development workflow:** Notion Forge *Workflow de développement* (ecosystem SoT) and MyClub *Workflow de développement* (project application); includes reference business cases / Phase Contract for important business phases; Cursor summary in `.cursor/rules/workflow.mdc`
