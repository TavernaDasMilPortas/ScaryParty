# Procedural sky — P.I.A.R.I.A.
 
No images, texture samples, HDRI, geometry clouds, particles, renderer features or GI refresh. The Resources shader is build-included. Existing TimeOfDayLightingDirector owns the material lifecycle; the Pizzeria network bridge reads only the replicated current night. No new RPCs, network variables or gameplay mutations. Tutorial (0), normal (1), threat (2), chaos (3+); retries retain the palette and a new run follows the replicated night. The clock drives daylight/crepuscule/night and moon visibility. Cloud motion uses existing NGO server time where available. The night transition is local smoothing (late joins settle immediately); not a synchronized animation start timestamp. The existing sky-only outline skip is preserved; cloud bands/edges are analytical. Ambient/fog/sun remain controlled by the existing director, not by the sky palette. Only styled gameplay is automatically affected; original/un-styled mode is preserved.

## Editor
Tools > Scary Party > Wizards > Visuals > Procedural Sky Studio. Create default profile if desired; defaults already work without an asset. Enter styled gameplay. Pick a profile, use it in Play Mode, freeze clock and test 17, 19, 22, 02 hours. Night -1 follows the live game; 0–3 previews locally. Save profile explicitly. To disable, set enableProceduralSky=false on the default profile. No scenes or existing assets are regenerated. Existing debug clock remains usable. 

## Acceptance checks (not executed in this environment)
- Unity imports shader and C# without errors; no pink material in URP or player build.
- Styled gameplay: compare 17h/19h/22h/02h; no horizon seams, no flicker on stars, inspect sky while rotating.
- Verify tutorial, N1→N2→N3, retry and new run; verify host/client/late join palette.
- Exit to lobby / switch style / disable profile; no material leak or sky replacement in unrelated scenes.
- Compare game view and build, inspect camera clear flags, outlines, interior lighting, fog, GPU Profiler on low-end settings.
- Verify editor changes persisted only when saved and local override -1 returns to the live palette. 

## Cutscene (UI gallery integration)
The two existing cutscene_01 definitions enable a camera-local procedural sky at 19h, preset 0. Change useProceduralSky, skyHour, skyNight or skyProfile in the CutsceneDefinition Inspector. The runtime camera Skybox component/material is installed before the first RenderTexture render and released on cleanup. Global RenderSettings, gameplay clock, ambient lights and fog are not changed by this camera override. Directly opening the cutscene scene without the playback service does not install this override. Validate preload, playback, skip, repeat and unload in Unity; compare gameplay before/after. Other scenes remain unchanged.
