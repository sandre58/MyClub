# Media capability

Transverse MyClub capability for storing and serving binary media (images in v1). Product domains hold **references** (`MediaId` / Guid) only — they do not own files or storage technology.

Play’Up composition root hosts the HTTP endpoints today. Competition / entry logos store a local `LogoMediaId` (Guid) and the SPA loads binaries exclusively via `GET /media/{id}/content`.

## Projects

| Project | Role |
| :------ | :--- |
| `MyClub.Media.Domain` | `MediaItem`, `MediaId`, allowlist / size / dimension policies |
| `MyClub.Media.Application` | `MediaService`, `IMediaRepository`, `IMediaStorage` |
| `MyClub.Media.Infrastructure` | `MediaDbContext` (schema `media`), `LocalFileMediaStorage`, DI |

## Configuration (Host)

| Key | Purpose |
| :-- | :------ |
| `ConnectionStrings:Media` | PostgreSQL for Media metadata (falls back to `ConnectionStrings:PlayUp` when omitted) |
| `Media:StorageRoot` | Local filesystem root for binaries (default `.local/media` under the Host content root; gitignored via `.local/`). **DevRunner must use the same root** (default resolves to the Host `.local/media`) so seeded files are visible via `GET /media/{id}/content`. |

The Host creates the storage folder at startup. If it cannot, it still starts, logs a warning with the cause, and `GET /health/ready` answers **503** until the folder exists and is writable. Readiness does not create the folder: restart the Host, or create the folder, after fixing the cause.

Apply migrations:

```bash
dotnet ef database update --project src/Media/MyClub.Media.Infrastructure --startup-project src/PlayUp/MyClub.PlayUp.Host --context MediaDbContext
```

## HTTP contract (composed in PlayUp Host)

| Method | Route | Body / notes |
| :----- | :---- | :----------- |
| `POST` | `/media` | `multipart/form-data` with field `file` → `201` + metadata |
| `GET` | `/media/{id}` | Metadata JSON |
| `GET` | `/media/{id}/content` | Binary stream + `Content-Type` + `X-Content-Type-Options: nosniff` on `200` responses |

`POST /media` limits the whole request body to the maximum file size plus 64 KiB for the multipart envelope. A larger request is refused without being read in full. Both that refusal and a file just over the maximum return HTTP 400 with `Media.PayloadTooLarge`. The Play’Up web client also checks the size of the chosen file and does not send anything for a file over the maximum; keep its value in sync with `MediaPolicies.MaxByteSize`.

There is no delete route: Media does not know which product data references an item, so deleting one could leave a broken logo.

Metadata JSON shape: `id`, `contentType`, `byteSize`, `originalName`, `createdAt`.

Failures use ProblemDetails with a `code` extension (e.g. `Media.InvalidContentType`, `Media.ContentTypeMismatch`, `Media.ImageDimensionsTooLarge`, `Media.ImageDimensionsUnreadable`, `Media.NotFound`).

## Orchestration rules

**Create**

1. Validate content type / size (`MediaItem.Create`), then read the whole payload into memory, never beyond the size limit
2. Check that the leading bytes match the **normalized** type (`media.ContentType`), not the raw part Content-Type. Matching is strict: a real JPEG declared `image/png` is refused. Signatures: PNG `89 50 4E 47 0D 0A 1A 0A`, JPEG `FF D8 FF`, WebP `RIFF` at bytes 0–3 and `WEBP` at bytes 8–11. A payload shorter than the signature is refused. Mismatch → `Media.ContentTypeMismatch` (HTTP 400); nothing is written.
3. Read the image dimensions from the headers, without decoding (`MediaImageDimensions`). Unreadable → `Media.ImageDimensionsUnreadable`; a side above the maximum → `Media.ImageDimensionsTooLarge` (both HTTP 400); nothing is written.
4. Write bytes via `IMediaStorage`
5. Persist metadata via `IMediaRepository`
6. If step 5 fails after step 4 succeeded → best-effort delete of the stored file

The check looks only at the signature. A polyglot file whose first bytes are a valid PNG, JPEG, or WebP signature is accepted even if later bytes are HTML or script.

Dimensions are those the headers declare:

- PNG: `IHDR`, which must be the first chunk.
- JPEG: the first baseline, extended, or progressive frame header, located the way libjpeg walks markers. Other frame types are refused.
- WebP: `VP8`, `VP8L`, or the `VP8X` canvas. Under `VP8X`, every image and animation frame must fit the canvas.

Known limits: a second image embedded in a JPEG (gain map, multi-picture) is not checked, and the number of frames of an animation is not bounded.

**Delete** (`MediaService.DeleteAsync`; PostgreSQL and filesystem are not one transaction)

No product code calls this operation. Do not expose it without a guard that refuses referenced media, including a logo assigned at the same time.

1. Load metadata (`Media.NotFound` if missing)
2. Delete metadata and save
3. Delete file — already missing = success; filesystem failure after metadata commit = `Media.StorageDeleteFailed` (orphan file; no GC in v1)

## Provisional policies (v1)

Not formal product Décisions yet:

- Allowed types: `image/png`, `image/jpeg`, `image/webp`
- Max size: 2 MiB
- Max image dimensions: 4096 px per side, checked on upload only; media already stored are served unchanged
- Content is immutable (new upload = new `MediaId`)
- Public read by id (Host has no auth yet)
- The original file name is informative only: directory parts and control characters are removed
- Successful `GET /media/{id}/content` responses send `X-Content-Type-Options: nosniff`. Error responses (`404` / `500`) on that route are not required to carry it. Media stored before this check remain served unchanged, with `nosniff` on new `200` responses. Responses already cached by clients (`Cache-Control: public, max-age=31536000, immutable`) do not gain `nosniff` until they are fetched again.
- No retention / soft-delete / thumbnails

## Play’Up logos

Competition and entry logos are `LogoMediaId` (Guid) in Play’Up Domain — **no** project reference to `Media.Domain`. Existence is checked at the Application boundary (`IMediaReferenceChecker`). Seeds import PNGs from `Development/Assets/seed-logos/` via Media create; the SPA uses `TeamCrest` → `/media/{id}/content` only.

Before upload, the web client re-encodes a chosen logo in the browser (`resizeLogo`): at most 256 px on the longest side, ratio kept, never enlarged, photo orientation applied. JPEG stays JPEG; PNG and WebP become PNG, so transparency is kept and an animation is reduced to one frame. Re-encoding drops photo metadata such as the GPS position. This is a client behaviour, not a server rule: `POST /media` still accepts any file within the policies above, and media already stored are unchanged.

## Decoupling note

`MediaId` lives in `MyClub.Media.Domain`. Play’Up Domain stores a local Guid VO (`LogoMediaId`) without referencing Media. Other domains may do the same until they need Media APIs.
