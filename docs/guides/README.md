# Developer guides

| Guide | Description |
| :---- | :---------- |
| [Getting started](getting-started.md) | From a clone to the running application with sample data |
| [Publishing](publishing.md) | Publish the Host with the web client, so that one process serves both |
| [Releases](releases.md) | Versions, artifacts and how to publish one |
| [Install with Docker](install-docker.md) | Production image and Compose stack on a Windows machine |
| [Install on Windows without Docker](install-windows.md) | Portable package with PostgreSQL, without .NET or administrator rights |
| [Troubleshooting](troubleshooting.md) | Common local failures and their fixes |
| [Seed catalog](seed-catalog.md) | DevRunner templates and scenarios |
| [Local persistence](local-persistence.md) | Docker Compose PostgreSQL for Host development; User Secrets; EF migrations; Compose vs Testcontainers |
| [Host exposure](host-exposure.md) | Play'Up Host listen URLs, local-only assumptions (decision A), misuse scenarios S3–S4, C1 dev guardrails |
| [HTTP API contract](http-api-contract.md) | Phase 12.8 Host JSON conventions (string enums, named DTOs, ProblemDetails) |
| [Media](media.md) | Transverse Media capability (schema `media`, local storage, `/api/media` endpoints) |
| [Cup structure forms](cup-structure-forms.md) | The three persisted shapes of a Cup phase |

Also:

- Setup and contribution workflow: [CONTRIBUTING.md](../../CONTRIBUTING.md)
- Project overview: [README.md](../../README.md)
- Architecture and decisions: Notion project *MyClub* (not duplicated in Git)
