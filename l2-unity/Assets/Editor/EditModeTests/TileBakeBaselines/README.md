# Tile bake structural baselines

JSON snapshots under this folder are **generated on Mac in Unity** — not hand-edited.

## Workflow

1. On clean `dev`, **before** rebaking a tile, record the known-good structural snapshot:

```bash
Unity -batchmode -quit -projectPath l2-unity -executeMethod L2TileBakeCli.Run \
  --tile l2_lobby --write-baseline
```

2. Rebake the tile (separate CLI invocation with the bake steps you need), then run with `--validate` to catch regressions. Validation runs after `AssetDatabase.SaveAssets()` and **fails when no baseline JSON exists yet** for that tile.

3. Update baselines only after intentional, verified changes (re-run `--write-baseline` on the Mac). `--write-baseline` refuses broken captures (null terrain diffuse, missing scripts/materials) unless you pass `--allow-broken-baseline`.

`--write-baseline` and `--validate-only` cannot be combined with `--steps` (utility-only modes).