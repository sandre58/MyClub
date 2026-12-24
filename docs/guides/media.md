# Media capability

Transverse MyClub capability for storing and serving binary media (images in v1). Product domains hold **references** (`MediaId` / Guid) only — they do not own files or storage technology.

Play’Up composition root hosts the HTTP endpoints today. Competition / entry logos store a local `LogoMediaId` (Guid) and the SPA loads binaries exclusively via `GET /media/{id}/content`.

## Projects

| Project | Role |
| :------ | :--- |
| `MyClub.Media.Domain` | `MediaItem`, `MediaId`, allowlist / size policies |
| `MyClub.Media.Application` | `MediaService`, `IMediaRepository`, `IMediaStorage` |
| `MyClub.Media.Infrastructure` | `MediaDbContext` (schema `media`), `LocalFileMediaStorage`, DI |

## Configuration (Host)

| Key | Purpose |
| :-- | :------ |
| `ConnectionStrings:Media` | PostgreSQL for Media metadata (falls back to `ConnectionStrings:PlayUp` when omitted) |
| `Media:StorageRoot` | Local filesystem root for binaries (default `.local/media` under the Host content root; gitignored via `.local/`). **DevRunner must use the same root** (default resolves to the Host `.local/media`) so seeded files are visible via `GET /media/{id}/content`. |

Apply migrations:

```bash
dotnet ef database update --project src/Media/MyClub.Media.Infrastructure --startup-project src/PlayUp/MyClub.PlayUp.Host --context MediaDbContext
```

## HTTP contract (composed in PlayUp Host)

| Method | Route | Body / notes |
| :----- | :---- | :----------- |
| `POST` | `/media` | `multipart/form-data` with field `file` → `201` + metadata |
| `GET` | `/media/{id}` | Metadata JSON |
| `GET` | `/media/{id}/content` | Binary stream + `Content-Type` |

There is no delete route: Media does not know which product data references an item, so deleting one could leave a broken logo.

Metadata JSON shape: `id`, `contentType`, `byteSize`, `originalName`, `createdAt`.

Failures use ProblemDetails with a `code` extension (e.g. `Media.InvalidContentType`, `Media.NotFound`).

## Orchestration rules

**Create**

1. Validate content type / size (`MediaItem.Create`)
2. Write bytes via `IMediaStorage`
3. Persist metadata via `IMediaRepository`
4. If step 3 fails after step 2 succeeded → best-effort delete of the stored file

**Delete** (`MediaService.DeleteAsync`; PostgreSQL and filesystem are not one transaction)

No product code calls this operation. Do not expose it without a guard that refuses referenced media, including a logo assigned at the same time.

1. Load metadata (`Media.NotFound` if missing)
2. Delete metadata and save
3. Delete file — already missing = success; filesystem failure after metadata commit = `Media.StorageDeleteFailed` (orphan file; no GC in v1)

## Provisional policies (v1)

Not formal product Décisions yet:

- Allowed types: `image/png`, `image/jpeg`, `image/webp`
- Max size: 2 MiB
- Content is immutable (new upload = new `MediaId`)
- Public read by id (Host has no auth yet)
- No retention / soft-delete / thumbnails

## Play’Up logos

Competition and entry logos are `LogoMediaId` (Guid) in Play’Up Domain — **no** project reference to `Media.Domain`. Existence is checked at the Application boundary (`IMediaReferenceChecker`). Seeds import PNGs from `Development/Assets/seed-logos/` via Media create; the SPA uses `TeamCrest` → `/media/{id}/content` only.

## Decoupling note

`MediaId` lives in `MyClub.Media.Domain`. Play’Up Domain stores a local Guid VO (`LogoMediaId`) without referencing Media. Other domains may do the same until they need Media APIs.
