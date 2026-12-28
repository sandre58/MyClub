# Internal / local test data only

Generated crests (invented club names, shield and badge artwork) for Play'Up DevRunner templates (local demo).
- `teams/`: one shield per dataset club, colored from the dataset kit colors.
- `competitions/`: one badge per dataset competition.

Imported into Media on seed (`logoAsset` → `LogoMediaId`); not served from the SPA `public/` folder.
When `MYCLUB_DEV_SEED_DATA` is set, optional `logos/<asset path>` files in that folder (same relative path as `logoAsset`, e.g. `logos/teams/as-navadard.png`) override the embedded PNGs.
The Development project is not part of any published artifact: the Host publish step fails if its assembly is included.
Do not treat as product design-system assets.
