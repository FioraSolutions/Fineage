#!/usr/bin/env bash
# Python guards shared by build-and-test (push) and pr-sanity (PR).
# Keep in sync: any new push-only check belongs here so PRs catch drift before merge.
set -euo pipefail

repo_root="$(cd "$(dirname "$0")/.." && pwd)"
cd "$repo_root"

python3 scripts/check-anim-rotation-hygiene.py
python3 -m unittest -q scripts/test_strip_anim_editor_curves.py
python3 scripts/strip_anim_editor_curves.py check
# effect-prefabs.txt must list every imported effect prefab. The EditMode test asserts the same thing,
# but unity-editmode is not a PR gate, so a new prefab without a re-run of build_skill_visual_runtime.py
# used to land red on dev (#2106 did).
python3 scripts/check-effect-prefab-index.py
python3 -m unittest -q scripts/test_mob_unresolved_vfx_3050_baseline.py
python3 -m unittest -q scripts/test_vfx_anchor_spec_3569.py
python3 -m unittest -q scripts/test_check_effect_start_location_shape.py
python3 scripts/check-effect-start-location-shape.py --strict
python3 scripts/check-runtime-effect-prefab-table-only.py
python3 tools/interlude-extract/test_effect_prefab_resolver.py
python3 scripts/test_prefab_nested_references.py
python3 scripts/check-prefab-nested-references.py
python3 scripts/check-runtime-repo-paths.py --self-test
python3 scripts/check-runtime-repo-paths.py
python3 scripts/check-streamingassets-runtime-paths.py --self-test
python3 -m unittest -q scripts/test_check_streamingassets_runtime_paths.py
python3 scripts/check-streamingassets-runtime-paths.py
python3 tools/interlude-extract/build_icon_index.py --check
python3 scripts/check-finder-copy-asset-names.py --self-test
python3 -m unittest -q scripts/test_check_finder_copy_asset_names.py
python3 scripts/check-finder-copy-asset-names.py --check
python3 scripts/check-frozen-incoming-packet-actions.py
python3 scripts/check-frozen-net-domain-maps.py
python3 scripts/check-no-os-vault-login.py
python3 scripts/check-net-zone-inbound-opcodes.py
python3 scripts/gen_imported_mesh_folders.py --check
python3 scripts/test_gen_imported_mesh_folders.py
python3 scripts/test_gen_npc_prefab_index.py
# --check also fails when indexed meshes still have prefab/model stem collisions.
python3 scripts/gen_npc_prefab_index.py --check --fail-on-resolvable-gap
python3 scripts/reconcile_npcgrp_interlude.py --check > /dev/null
python3 scripts/check_sysstring_c6_parity.py --check
python3 scripts/check_systemmsg_c6_parity.py --check
python3 scripts/check_npcname_c6_parity.py --check
python3 scripts/check_skillname_c6_parity.py --check
python3 scripts/check_skillgrp_c6_parity.py --check
python3 scripts/check_npcgrp_c6_parity.py --check
python3 scripts/check_classic_runtime_tables_3140.py --check
python3 -m unittest -q scripts/test_check_classic_runtime_tables_3140.py
python3 scripts/check_npcgrp_interlude_coverage.py --check
python3 scripts/strip_noninterlude_npcgrp_packages.py --check > /dev/null
python3 scripts/strip_unimported_npcgrp_packages.py --check > /dev/null
python3 scripts/gen-npc-quest-list.py --check
python3 scripts/check-single-psk-importer.py
python3 -m unittest -q scripts/test_export_part_rig_metadata.py
python3 scripts/check-part-rig-metadata-accessory-coverage.py
python3 scripts/compare_fbx_bh_part_rig_metadata.py

python3 scripts/check-release-secrets.py --self-test
python3 scripts/bake-playtest-endpoint.py --self-test
python3 scripts/resolve-playtest-endpoints.py --self-test
python3 scripts/release-notes.py --self-test
python3 scripts/pack-client.py --self-test

python3 scripts/check-client-asmdef-layout.py
python3 scripts/check-deco-archive-fixture.py
python3 scripts/check-deco-density-mask-reader.py
python3 -m unittest -q scripts/test_check_deco_density_mask_reader.py
python3 scripts/check-terrain-deco-mesh-gap.py --self-test
python3 -m unittest -q scripts/test_check_terrain_deco_mesh_gap.py
python3 scripts/check-terrain-deco-mesh-gap.py --check
python3 scripts/check-inclient-tile-streaming-gap.py --self-test
python3 -m unittest -q scripts/test_check_inclient_tile_streaming_gap.py
python3 scripts/check-inclient-tile-streaming-gap.py --check
python3 scripts/check-unity-meta-guids.py
python3 scripts/test_unity_meta_integrity.py
python3 scripts/check-unity-meta-integrity.py
# A meta in the old serialization (buildTarget: iPhone, TextureImporter serializedVersion < 13) is
# rewritten by Unity before it imports, which invalidates the artifact the restored Library holds and
# makes every unity-editmode run reimport the whole tree (#2211).
python3 scripts/check-unity-meta-serialization.py
python3 scripts/check-lobby-not-a-bake-fork.py --self-test
python3 scripts/check-lobby-not-a-bake-fork.py
python3 scripts/check-interlude-window-layout.py
python3 scripts/check-single-facing-path.py
python3 scripts/check-clip-rig-contract-single-path.py
# One URP Global Settings asset: a duplicate under Plugins/ silently won the GraphicsSettings pointer and
# turned Compatibility Mode on, which the URP prebuild validator refuses (red release build, #2126).
python3 scripts/check-single-urp-global-settings.py
python3 scripts/check-unity-editmode-guards.py
python3 -m unittest -q scripts/test_check_unity_editmode_guards.py
python3 scripts/check-client-l10n-meta-format-tokens.py
python3 scripts/check-weapon-charge-beast-meshes.py
python3 scripts/check-weapon-prefab-marker-baseline.py --self-test
python3 -m unittest -q scripts/test_check_weapon_prefab_marker_baseline.py
python3 scripts/check-hero-weapon-markers.py
python3 scripts/check-weapon-prefab-marker-baseline.py --check
bash scripts/check-interlude-javac.sh
python3 -m unittest -q tools/interlude/test_merge_level_bsp.py
python3 scripts/test_l2_drawscale3d_parse.py
python3 tools/interlude-extract/build_staticmesh_material_shader_roles.py --check
python3 tools/interlude-extract/lobby_mesh_resolve.py --check
python3 tools/interlude-extract/check_lobby_camera_zone.py
python3 tools/interlude-extract/build_lobby_cameras.py --check
python3 tools/interlude-extract/terrain_map_ref.py check-manifest
(cd tools/interlude-extract && python3 -m unittest -q test_terrain_map_ref test_repair_dump_arrays test_check_props_corpus test_import_ue2_props test_ue2_indexes test_music_bank_util test_staticmesh_props_from_meta test_build_staticmesh_material_shader_roles)
python3 scripts/test_check_music_volume_bank_coverage.py
python3 scripts/check-ue2-material-single-path.py --self-test
python3 scripts/check-ue2-material-single-path.py
python3 scripts/check-render-state-writers.py --self-test
python3 scripts/check-render-state-writers.py
python3 scripts/check-alpha-clip-probes.py --self-test
python3 scripts/check-alpha-clip-probes.py
python3 scripts/check-icon-folder-single-path.py --self-test
python3 scripts/check-icon-folder-single-path.py
python3 scripts/check-texture-alpha-import.py
python3 -m unittest -q scripts/test_l2_alpha_test_reference_index.py
python3 scripts/check-alpha-cutout-mip-reference.py
python3 scripts/check-texture-dimensions.py --self-test
python3 scripts/check-texture-dimensions.py
python3 scripts/test_texture_export_optimize.py
unknown_arg_err="$(mktemp)"
set +e
bash scripts/login-lobby-rebuild.sh --not-a-real-flag >"$unknown_arg_err" 2>&1
unknown_arg_status=$?
set -e
if [[ "$unknown_arg_status" -ne 2 ]] || ! grep -q "unknown argument '--not-a-real-flag'" "$unknown_arg_err"; then
  echo "ci-client-guards: login-lobby-rebuild.sh unknown argument exited $unknown_arg_status" >&2
  cat "$unknown_arg_err" >&2
  rm -f "$unknown_arg_err"
  exit 1
fi
rm -f "$unknown_arg_err"

python3 scripts/test_asset_import_policy_meta.py
python3 scripts/test_import_policy_rules.py
python3 scripts/test_source_alpha.py
python3 scripts/check-music-volume-musicinfo.py
python3 scripts/check-music-volume-bank-coverage.py
python3 scripts/check-asset-import-policy.py
python3 scripts/test_embedded_mesh_readable.py
python3 scripts/check-embedded-mesh-readable.py
python3 scripts/audit-asset-meta.py --check --summary

python3 scripts/check-npc-monster-meter-contract.py
python3 scripts/check-weapon-mesh-topology.py
python3 scripts/check-interlude-arrow-assets.py
python3 scripts/check-elven-bsp-csg-fixtures.py
python3 scripts/check-terrain-layer-contract.py
python3 scripts/check-terrain-prefab-root-y.py
python3 scripts/check-terrain-alphamap-asset-names.py --self-test
python3 scripts/check-terrain-alphamap-asset-names.py
python3 scripts/check-terrain-layer-array-resolution.py --self-test
python3 scripts/check-terrain-layer-array-resolution.py
python3 scripts/check-bake-asset-write-in-place.py --self-test
python3 scripts/check-bake-asset-write-in-place.py
python3 scripts/audit-char-create-hair-prefabs.py --self-test
python3 scripts/audit-char-create-hair-prefabs.py
python3 scripts/audit-actor-alpha-materials.py
python3 scripts/check-paperdoll-armor-shader.py
python3 scripts/check-armor-material-coverage.py --self-test
python3 scripts/check-armor-material-coverage.py
python3 scripts/check-lineage-accessory-batch.py
python3 scripts/check-npc-material-coverage.py --self-test
python3 scripts/check-npc-material-coverage.py
python3 scripts/check-npc-monster-actor-materials.py --self-test
python3 scripts/check-npc-monster-actor-materials.py
python3 scripts/check-npc-client-coverage.py --self-test
python3 -m unittest -q scripts/test_check_npc_client_coverage.py
python3 scripts/check-npc-client-coverage.py --check
python3 scripts/check-l2-actor-material-setup-parity.py --self-test
python3 scripts/check-l2-actor-material-setup-parity.py
python3 scripts/check-world-emitter-sources.py --self-test
python3 scripts/check-world-emitter-sources.py
python3 scripts/check-world-emitter-prefabs.py --self-test
python3 scripts/check-world-emitter-prefabs.py
python3 scripts/check-shader-depth-passes.py --self-test
python3 scripts/check-shader-depth-passes.py
python3 scripts/check-tree-wind-sway.py
python3 scripts/staticmesh_sway_actors.py
python3 scripts/test_staticmesh_sway.py
python3 scripts/staticmesh_actor_render.py
python3 -m unittest -q scripts/test_staticmesh_actor_render.py
python3 scripts/check_staticmesh_sun_mask_coverage.py
python3 scripts/staticmesh_lod_range.py
python3 scripts/test_tree_sway_materials.py
python3 scripts/check-tree-bark-material-albedo.py --self-test
python3 scripts/check-tree-bark-material-albedo.py
python3 -m unittest -q scripts/test_tree_bark_material_albedo.py
python3 scripts/check-dion-town-material-albedo.py --self-test
python3 scripts/check-dion-town-material-albedo.py
python3 scripts/check-dion-20-22-city-wall-material-slots.py --self-test
python3 -m unittest -q scripts/test_check_dion_20_22_city_wall_material_slots.py
python3 scripts/check-dion-20-22-city-wall-material-slots.py
python3 scripts/check-baked-staticmesh-material-submesh-parity.py --self-test
python3 -m unittest -q scripts/test_check_baked_staticmesh_material_submesh_parity.py
python3 scripts/check-baked-staticmesh-material-submesh-parity.py
python3 scripts/check-world-material-albedo.py --self-test
python3 scripts/check-world-material-albedo.py
python3 -m unittest -q scripts/test_committed_mat_albedo_guids.py
python3 scripts/test_meta_dump_resolver.py
python3 -m unittest -q scripts/test_sma_collision_flags.py
python3 scripts/check-meta-dump-resolver-usage.py --self-test
python3 scripts/check-meta-dump-resolver-usage.py
# The t3d actor set must equal the live actors of the official level dump. Without this the
# phantom bDeleteMe actors #2064 removed would drift back in with the next Phase A write.
python3 tools/interlude-extract/reconcile_sma_actors.py --check
python3 tools/interlude-extract/patch_t3d_sma_collision.py --check
python3 tools/interlude-extract/patch_t3d_actor_rotations.py --check
# Baked StaticMeshes.prefab must not retain mesh instances that are not in Meta/<tile>.t3d (#2548).
# Expand the tile list as more Orc Village / world tiles are reconciled (see prune_staticmeshes_prefab_from_t3d.py --all-tiles).
python3 -m unittest scripts/test_prune_staticmeshes_prefab_from_t3d.py
python3 scripts/prune_staticmeshes_prefab_from_t3d.py --tile 18_14
python3 scripts/check-tile-staticmesh-parity.py --self-test
python3 -m unittest -q scripts/test_check_tile_staticmesh_parity.py
python3 scripts/check-tile-staticmesh-parity.py --check
python3 scripts/check-water-materials.py
python3 scripts/check-world-material-modulate2x.py --self-test
python3 scripts/check-world-material-modulate2x.py
python3 scripts/check-dion-nv-wood-material-package.py --self-test
python3 scripts/check-dion-nv-wood-material-package.py
python3 scripts/check-world-bare-texture-alpha-cutout.py --self-test
python3 scripts/check-world-bare-texture-alpha-cutout.py
python3 -m unittest -q scripts/test_shader_world_diffuse.py
python3 -m unittest -q scripts/test_rebake_world_shader_material_albedo.py tools/interlude/test_export_world_shader_missing_diffuses.py
python3 -m unittest -q tools/interlude/test_export_audit_texture_gaps.py tools/interlude/test_import_audit_texture_gaps.py
python3 scripts/check-shader-mask-side-albedo.py --self-test
python3 scripts/check-shader-mask-side-albedo.py
python3 scripts/check-uu-scale-single-definition.py
python3 scripts/check-terrain-intensity.py
python3 scripts/check-terrain-data-layout.py
python3 scripts/check-terrain-mesh-grid.py
python3 -m unittest -q scripts/test_check_major_town_tile_integrity.py
python3 scripts/check-major-town-tile-integrity.py --self-test
python3 scripts/check-major-town-tile-integrity.py --check
python3 scripts/check-town-tile-geometry.py --self-test
python3 -m unittest -q scripts/test_check_town_tile_geometry.py
python3 scripts/check-town-tile-geometry.py --check
python3 -m unittest -q scripts/test_audit_world_tiles.py scripts/test_audit_material_texture_gaps.py tools/interlude/test_export_audit_shader_gaps.py
python3 scripts/audit_world_tiles.py --check

backend_contract="${FINEAGE_BACKEND_CONTRACT:-}"
if [[ -z "$backend_contract" && -n "${GITHUB_WORKSPACE:-}" ]]; then
  backend_contract="$GITHUB_WORKSPACE/Fineage-Backend/src/Fineage.Net.Contract"
fi
if [[ -z "$backend_contract" ]]; then
  sibling_backend="$(cd "$repo_root/.." && pwd)/Fineage-Backend/src/Fineage.Net.Contract"
  if [[ -d "$sibling_backend" ]]; then
    backend_contract="$sibling_backend"
  fi
fi
if [[ ! -d "$backend_contract" ]]; then
  echo "ci-client-guards: Fineage-Backend Net contract missing at $backend_contract" >&2
  exit 1
fi

python3 scripts/test_net_contract_unity_cs9.py

FINEAGE_REQUIRE_CONTRACT_SYNC=1 python3 scripts/sync-net-contract.py --check \
  --backend "$backend_contract" \
  --ref ''

python3 scripts/check-net-contract-unity-compile.py
# Skill-flow step 6: MagicSkillUse kinds (potions, charges) are generated from the backend's Mobius data.
FINEAGE_REQUIRE_CONTRACT_SYNC=1 python3 scripts/gen-magic-skill-use-kinds.py --check \
  --backend "$(dirname "$(dirname "$backend_contract")")"
python3 scripts/ci-unity-test-selection.py --self-check
python3 scripts/test_ci_unity_test_selection.py
python3 scripts/test_ci_pr_changed_paths.py
# #2288: the Library cache key must be content-addressed, or every run reimports the asset tree.
python3 scripts/test_ci_unity_library_cache.py
python3 scripts/test_fineage_ci_osx_build_settings.py
python3 scripts/test_release_client_platform_library_cache.py
python3 scripts/test_release_clients_platform_retry.py
