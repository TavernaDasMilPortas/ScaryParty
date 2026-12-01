# Monster preset integration

Campaign host and client proxies use the same authored prefab factory. It now binds the active VisualStyleManager with a monster-specific context, observes style changes and preserves the original per-slot colors/materials until exact mappings are generated. No player tint or generic role substitution is used for these authored monsters.

The gameplay-reachable wizard scan now discovers the generated Visual_* enemy prefabs and their actual renderer materials. After pulling, run the existing Global Cel Shading Wizard discovery and incremental material synchronization for the selected preset, then save and commit the generated material library/assets. Existing flat_graphic mappings did not include the new authored monster materials; this commit adds the integration, not editor-generated preset materials. Unity compilation and visual testing remain local requirements.
