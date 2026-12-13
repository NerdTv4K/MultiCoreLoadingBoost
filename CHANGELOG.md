# Changelog

## 1.0.4 TEST (2026-12-13)

**Fixed:** after loading a city some road nodes could not be selected and the sky showed where the road should be ([#2](https://github.com/NerdTv4K/MultiCoreLoadingBoost/issues/2), thanks Leni-Vienne).

- **Symptom:** a few nodes (18 of ~12,000 in the report) were missing from `NetManager.m_nodeGrid` after loading, between `NetManager.Data.AfterDeserialize` and the end of `TerrainManager.UpdateData`.
- **Cause:** the terrain code pauses parallel work whenever the game moves a node (`NetManager.MoveNode`). Its prefix/postfix took `object[] __args` and were applied to every `MoveNode` overload, including the private `MoveNode(ushort node, ref NetNode data, Vector3 position)`. With `__args`, Harmony copies the boxed arguments back into `ref` parameters after the patch, so the pre-move copy of `NetNode` (with the old `m_nextGridNode`) was written back over the moved node and the grid cell's linked list got cut.
- **Fix:** typed patches (`ushort`/`uint __0`, `Vector3 position`) passed by value – nothing is written back. The `uint` variant covers Limit Changer's full mode. An overload with an unexpected shape now disables the terrain speed-up (the game's own code runs) instead of being patched blindly.
- Saves are not affected: the game rebuilds `m_nodeGrid` on every load.

## 1.0.3 TEST (2026-12-12)

- Terrain patches are applied only while a city is loading and removed right after (Move It / Network Multitool slowdowns during gameplay).
- Faster game exit (option).

## 1.0.2 TEST

- The loading panel hides when another mod stops the city from loading.

## 1.0.1 TEST

- Faster toolbar build, terrain in parallel with Intersection Marking Tool, "Loading mods" message, 9 languages.
