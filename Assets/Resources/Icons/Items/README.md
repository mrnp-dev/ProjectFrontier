Item icons: put `<itemId>.png` here (e.g. `moonmint_seed.png`); missing files fall back to placeholders. Use the `ItemCatalog` id.

Import settings for real PNGs (otherwise `Resources.Load<Sprite>` returns null and the placeholder shows silently):
- Texture Type: Sprite (2D and UI)
- Filter Mode: Point (no filter)
- Generate Mip Maps: off
