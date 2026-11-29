# Lobby: preview 3D isolation and layout regression
Base: fede5f4d842f3ea90418b406c23818a90d1a6469

The lobby board already matches the provided HTML 1920x1080 positions and uses the supplied art (including a room-card texture with dynamic name/count removed). Preserve the existing UXML and presenter rather than replacing the network/UI stack.

## Static findings
CharacterAppearance previously called ApplyHierarchyOrFallback in Awake, which creates a VisualStyleBinder. Gameplay manager scans included inactive renderers and could record/replace/restore preview materials. Preview tint also called gameplay zone lighting. These are confirmed paths, not a confirmed reproduction of flicker.

## Changes
Preview owns its render target (portrait, 24-bit depth), dedicated CharacterPreview layer/camera/light, original prefab material slot snapshot and explicit local resolution of the configured gameplay preset. No gameplay binder registration or zone lighting. Global material resolver ignores preview layer. Reapply original slots and tint on each activation. Lobby only activates when opened; room card join saves profile; failed async connect no longer proactively disables preview. Retain reference geometry and add a small interior viewport margin.

## Unity verification (not executed here)
1. Open lobby at 1920x1080, 1280x720 and ultrawide. Compare the three panel coordinates, swatches, inputs, preview margins and room list to the HTML. Check back, refresh, create, join by room/card/code/LAN and session options.
2. Select each color. Verify apron/eyes do not change, body does, drag works, full head and feet visible.
3. Host/join, enter gameplay, exit to lobby, repeat at least 5 times as host and client. In Frame Debugger verify one preview camera, target, mesh and stable material slots. Check the active style stays flat_graphic (or configured preset).
4. Test failed join: preview remains visible. Test lobby -> waiting room -> lobby and return after gameplay.
5. Inspect CharacterPreview layer, camera culling and light mask. Compare materials to prefab and selected style, verify no preview renderer tracked by gameplay resolver. If flicker remains, capture Frame Debugger + RenderTexture and inspect URP screen-space outline passes, global lighting shader state and overlapping renderers.
6. Test style disabled and another preset. Check no compile errors, no gameplay material regression and no leaked render targets on repeated scene transitions.
