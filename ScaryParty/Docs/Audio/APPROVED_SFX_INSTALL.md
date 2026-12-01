# Approved sounds — 2026-12-01

The user supplied sons.zip; 37 derived mono PCM WAV assets with stable .meta GUIDs were prepared in PIARIA_Sons_Aprovados.zip separately because this GitHub connector cannot transfer the binary attachment from the local file environment. This commit contains the runtime integration and idempotent Unity editor importer only; it deliberately does not reference absent binary GUIDs. Previous cues remain available until installation.

## Install
1. Pull codex/enemy-arena-animations.
2. Extract PIARIA_Sons_Aprovados.zip into ScaryParty (the directory containing Assets and ProjectSettings).
3. Open Unity. ApprovedSfxImporter detects the approved folder and binds the clips when import finishes. If necessary use Tools > Scary Party > Audio > Aplicar sons aprovados. It saves the seven enemy profiles and GameplaySoundLibrary; its marker prevents accidental reapplication. Commit the WAV files, their .meta files, credits and updated .asset files together.
4. Verify in Animation Audio Studio, EnemyArena and gameplay with host + client on matching builds. No Unity compile or playtest was performed remotely.

## Decisions
- Vampires: three composite wing + screech variants, quieter snarls, swishes, landing.
- Werewolves: six cut snarls, swishes for attack/lunge; no independent howl.
- Zombies: approved moans on attacks; keep Giulia footsteps with lower pitch, no new shuffling sample.
- Ghost: teleport original/reversed, shortened breath attack and rare breathing movement cue; no footsteps.
- All characters: same six pain variations from the same bank on actual damage, no species-specific voice; shared four death variations. Monster deaths retain editable cues; human death follows replicated combat state.
- Four thwacks for confirmed impact, not attack anticipation. Reload: pistol and long-gun foley (rifle recording used provisionally for shotgun); local reload only, not networked start. Landing uses grounded transition; no jump effort sound. Reuse landing at low pitch for body fall, existing clothing sounds for seating; no separate chair sound. Giulia's player animation cues stay unchanged.
- Files were selected by names, waveform duration and silence boundaries, not by an actual listening audition. Unity timing and loudness require validation.
- Original licensing files supplied for bat, thwack and undead packs are included. The source links in the previous audio report are supplemented by the attribution file in the package. Verify remaining sources marked unconfirmed before public distribution. No additional external audio was downloaded.

## Expected files
Assets/Piaaria/Audio/SFX/Approved/ (37 WAVs + .meta)
Assets/Piaaria/Resources/AnimationAudio/Enemies/*.asset (updated after import)
Assets/Piaaria/Resources/AnimationAudio/GameplaySoundLibrary.asset (updated after import)
