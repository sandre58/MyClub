# Architecture

A modular monolith: one product (Play'Up), one transverse module (Media), one Host. Why it is built this way is recorded in Notion, [Architecture technique](https://app.notion.com/p/3b275fb92d1081f8984beacf453978b5) (access required).

## Projects

| Project | Role |
| :------ | :--- |
| `PlayUp.Domain` | Business model and invariants. Depends on nothing else in the product. |
| `PlayUp.Application` | Use cases, ports, `UseCaseExecutor`. |
| `PlayUp.Infrastructure` | EF Core and PostgreSQL implementations of the ports. |
| `PlayUp.Host` | Composition root and HTTP endpoints. |
| `PlayUp/web` | React SPA; talks to the Host over `/api` only. |
| `Media.*` | Images (Domain / Application / Infrastructure), composed by the Play'Up Host. |
| `DesignSystem/web` | `@myclub/design-system`, application-agnostic. |
| `PlayUp.TestKit` | Domain situations shared by tests and seeds. |
| `PlayUp.Development` | Seed templates and scenarios, built through use cases. |
| `PlayUp.DevRunner` | Local CLI: setup, reset, seed. |

## Dependencies

| Project | References |
| :------ | :--------- |
| Domain | nothing |
| Application | Domain |
| Infrastructure | Application, Domain |
| Host | Domain, Application, Infrastructure, Media.Infrastructure |
| TestKit | Domain, Application |
| Development | Domain, Application, Media.Application |
| DevRunner | Development, Infrastructure, Media.Infrastructure |

The Host never references Development, DevRunner or TestKit.

## Path of a request

```text
React page → TanStack Query → fetch /api/…
  → Host endpoint (binds the request)
  → UseCaseExecutor (named method)
      load through ports → static use case → Domain
      command: one SaveChanges (aggregate + outbox events)
      read: saves nothing
  → DTO, 204 or ProblemDetails
```

Media endpoints go through `MediaService` instead of `UseCaseExecutor`.

## More

- [HTTP API contract](guides/http-api-contract.md)
- [Local persistence](guides/local-persistence.md) · [Media](guides/media.md) · [Host exposure](guides/host-exposure.md)
