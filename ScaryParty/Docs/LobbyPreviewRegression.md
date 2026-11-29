# Lobby / Ready Room: visual-only character preview

The existing HTML-aligned UI Toolkit layout is retained. PiariaLobbyPreview is a variant of the canonical CharacterVisual prefab, retaining its mesh, skeleton and source material references without duplicating the FBX. It explicitly removes CharacterAppearance and CharacterVisualController, and overrides the Animator controller with CharacterPreviewIdle (one Idle state, no parameters, transitions, gameplay behaviours or animation events at runtime).

CharacterPreviewRig validates the full prefab hierarchy before instantiating it. Only Transform, Animator, SkinnedMeshRenderer, MeshRenderer and MeshFilter are allowed. No gameplay prefab fallback. If a future source prefab change adds a gameplay component, explicitly remove it from the preview variant in the Inspector; the preview deliberately refuses to instantiate unsafe prefabs.

At open: instantiate, assign CharacterPreview layer, resolve the configured gameplay preset once from original materials, clone each resolved material, apply body-slot tint, allocate a private RenderTexture and enable the camera/light. Gameplay material resolver skips the preview layer. Color edits only use a MaterialPropertyBlock on the body slot; no material resolution on color edits. Animation/drag are visual only. At close: detach all UI texture references, disable camera/light/model, destroy instance and owned materials, release/destroy texture. Reopen builds a fresh instance. The profile and ready-room local avatar intentionally share the one preview while that screen is open.

## Unity verification (not executed in this environment)
1. Inspect PiariaLobbyPreview: no MonoBehaviours or missing scripts on any child; Animator uses CharacterPreviewIdle and the existing Character_Idle clip; no FBX duplication.
2. Lobby and Ready Room: check idle, full head/feet, drag, 5 colors, apron/eyes unchanged, configured flat_graphic and another preset, disabled preset.
3. Close/reopen lobby and Ready Room; host/client enter gameplay and return 5 times. Verify no flicker, no stale RT, same correct material slots and no leaked material instances. Frame Debugger: one preview camera and model. Memory Profiler: no cumulative allocations after close and end of frame.
4. Test failed room connection, local avatar card and profile editor, session transitions, and network disconnect. Ensure no gameplay appearance regressions.
5. If flicker persists inspect shared URP renderer feature and shader global changes; these are not guaranteed isolated by GameObject layers. Validate actual Unity import, compile and Play Mode before merging.
