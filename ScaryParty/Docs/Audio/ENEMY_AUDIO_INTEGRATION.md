# Enemy animation and audio integration

## Shared gameplay / arena
Seven variants use EnemyPresentationCatalog in Resources, the same generated visual prefabs/controllers, and profiles under Resources/AnimationAudio/Enemies. Server/client choose the same variant by monster ID; previous visual catalog remains a fallback. No changes to main from these feature commits. The authoritative simulation remains in MonsterNpcController. NetMonsterDto adds action sequence/kind; use matching builds on all PCs.

## Animation
13 authored FBX states per variant plus SitDown, SitIdle and StandUp. Generic rigs use named transforms: EnemySeatRetargeter copies rotation curves and relative pelvis translation from the human clips to each monster's actual rig path on editor load; generated .anim files need to be saved/committed after a successful local run. This is not a verified humanoid retarget; check seat height, hands, feet and deformation. Tools > Scary Party > Inimigos > Atualizar animacoes de sentar re-runs the operation. It does not overwrite existing generated clips. If fewer than 6 mapped bones, a warning is emitted and the affected state needs manual correction. Animation Audio Studio recognizes monster clips and selects their matching profile and model.

## Audio
Player profile authored by Giulia preserved (added Step-7 variation); her effects are also routed through GameplaySoundLibrary for validated gameplay events and UI. Enemy profiles: 79 cue entries, with quieter vampire footfalls, lower werewolf/zombie steps, no literal footsteps for ghosts, foley and reactions, species-specific lunge/blink/roof cues. Each cue is editable. Existing voices used as temporary stylized placeholders, not verified against recordings. The rooftop cue uses BatSwarm_Procedural.wav, an original synthesized 1-second approximation of wing flutter and squeaks, not an animal recording or an external library file. Landing uses existing woosh. 

## External SFX research (not imported: download attempts blocked)
- Bat Screeches, AntumDeluge (based on polymorpheva), CC0: https://opengameart.org/content/bat-screeches — https://opengameart.org/sites/default/files/bat.zip
- Large Wings Flap, AntumDeluge (based on dave.des), CC0: https://opengameart.org/content/large-wings-flap — https://opengameart.org/sites/default/files/wings_flap_large.zip
- Bat wings, Gammelsmurfen778, CC0: https://freesound.org/people/Gammelsmurfen778/sounds/546823/ (login required)
- Monster snarls, Darsycho, CC0: https://opengameart.org/content/monster-snarls — https://opengameart.org/sites/default/files/monster-snarl-attack.ogg
- Ghostmonster sounds, CC0: https://opengameart.org/content/ghostmonster-sounds
- 80 CC0 creature SFX: https://opengameart.org/content/80-cc0-creature-sfx
No external audio binary or license attribution was falsely marked imported.

## Local validation
1. Pull feature branch. Open Unity, wait for imports, inspect Console and retargeted clips; re-run menu if necessary. Do not commit failed generated assets.
2. EnemyArena scene: preview all 16 states, check each model and each audio profile, spawn aggressive rooftop vampire, verify flutter + landing.
3. GameScene with two peers on same commit: spawn all species, inspect model parity, movement, attacks, death, ghost blink, rooftop vampire, seated customers, gunshots, UI, order feedback. Verify mixer and voice volume. No Unity Editor / Play Mode / audio audition was executed by this remote integration.
4. Ensure actual model eye feedback, placement, collisions and source retargeting look correct before merging main.
