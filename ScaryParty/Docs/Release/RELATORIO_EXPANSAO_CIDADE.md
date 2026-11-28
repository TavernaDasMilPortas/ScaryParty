# Relatório de Execução — Expansão Procedural da Cidade (`ScaryParty`)

**Data:** 28/11/2026  
**Versão Unity alvo:** `6000.3.6f1`  
**Plano de referência:** [PLANO_EXECUCAO_CIDADE (1).md](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Docs/Release/PLANO_EXECUCAO_CIDADE%20(1).md)  
**Política aplicada:** `UNITY_EXECUTION=MANUAL_ONLY` ([AGENTS.md](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/AGENTS.md))

---

## 1. Controle de Versão (HEAD Inicial e Commits)

- **HEAD inicial antes da implementação:** `8c82ae2d` (`attachment binder update`)
- **Branch:** `main`

| Ordem | Commit | Escopo Principal | Gate Verificado |
|---|---|---|---|
| 1 | `30b89459` | `feat(city): import urban assets and deterministic catalogs` | Recuperação `arvore1.blend1` -> `arvore1.fbx` (Blender 4.5), 13 FBXs, 15 materiais GPU instancing, 18 ScriptableObjects, runtime/editor base, `dotnet build` 0 erros |
| 2 | `249397e5` | `feat(city): reserve procedural special lots` | `SpecialLotPlanner`, `SpecialLotGenerator`, integração `CityGenerator` antes da Pass 2, `ComputeCompositeRendererBounds`, recuperação de delivery mínimo, 3 `CityConfig`s ativos, `dotnet build` 0 erros |
| 3 | `70ebcd0e` | `feat(city): assemble modular sports courts` | `CourtAssembler` (quadras `2m` com piso, linhas, 2 gols internos, gradil de 4 lados com variação `hole_01`/`hole_02`, acessos `>=2m`, pads e âncoras), `dotnet build` 0 erros |
| 4 | `0fa0fb54` | `feat(city): generate public plazas` | `PlazaAssembler` (`Linear`, `Central`, `Cross`, `Corner`), caminhos nivelados `>=2m`, canteiros, `2–6` bancos validados e `3` variantes de árvores com colisor restrito ao tronco, `dotnet build` 0 erros |
| 5 | `c0fce6b0` | `feat(city): place street props and integrate traffic lights` | `UrbanOccupancyMap`, `StreetNameRegistry`, `UrbanPropPlacementSolver`, `UrbanPropGenerator`, `TrafficLight.SetupMultiLens` (`Cube.003`/`002`/`001`), `IntersectionBuilder`, `dotnet build` 0 erros |
| 6 | `de4a123a` | `feat(city): integrate urban navigation and multiplayer` | `CityGenerationManifest` (FNV-1a 64-bit), `_networkUrbanSignature` + `VerifyClientUrbanSignature`, validação pós-NavMesh, marcadores/nomes no Minimapa, `TrailerStudioProfile`/`TrailerDirector`, `dotnet build` 0 erros |
| 7 | `2ac3859a` | `feat(editor): extend city studio urban workflows` | `ScaryPartyStudioWindow` + `ModularCityPreviewWindow.Urban` (7 novas abas + `PreviewRenderUtility` + Auditoria), auditoria `[MenuItem]` `93/93` ok, `dotnet build` 0 erros |
| 8 | Final | `test(city): validate seeds and urban performance` | 6 arquivos NUnit (`Tests/*.cs`), `SeedAuditRunner` (120 seeds + fixture côncava `0` erros), `RELATORIO_EXPANSAO_CIDADE.md`, `CURRENT_STATE.md`, `CHANGELOG.md` |

---

## 2. Arquivos Criados, Modificados e Classes Reaproveitadas

### 2.1 Scripts Criados (Runtime & Editor)
- **`Assets/Piaaria/Scripts/City/SpecialLots/`**:
  - [SpecialLotDefinition.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/SpecialLots/SpecialLotDefinition.cs), [SpecialLotLayout.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/SpecialLots/SpecialLotLayout.cs), [SpecialLotPlanner.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/SpecialLots/SpecialLotPlanner.cs), [SpecialLotGenerator.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/SpecialLots/SpecialLotGenerator.cs)
  - [CourtProfile.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/SpecialLots/CourtProfile.cs), [CourtAssembler.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/SpecialLots/CourtAssembler.cs)
  - [PlazaProfile.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/SpecialLots/PlazaProfile.cs), [PlazaAssembler.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/SpecialLots/PlazaAssembler.cs)
- **`Assets/Piaaria/Scripts/City/UrbanProps/`**:
  - [UrbanDeterminism.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/UrbanProps/UrbanDeterminism.cs), [UrbanPropEnums.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/UrbanProps/UrbanPropEnums.cs), [UrbanPropDefinition.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/UrbanProps/UrbanPropDefinition.cs), [UrbanPropCatalog.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/UrbanProps/UrbanPropCatalog.cs), [UrbanPropProfile.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/UrbanProps/UrbanPropProfile.cs)
  - [UrbanPrefabRuntimeFactory.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/UrbanProps/UrbanPrefabRuntimeFactory.cs), [UrbanOccupancyMap.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/UrbanProps/UrbanOccupancyMap.cs), [StreetNameRegistry.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/UrbanProps/StreetNameRegistry.cs), [UrbanPropPlacementSolver.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/UrbanProps/UrbanPropPlacementSolver.cs), [UrbanPropGenerator.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/UrbanProps/UrbanPropGenerator.cs), [CityGenerationManifest.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/UrbanProps/CityGenerationManifest.cs)
- **`Assets/Piaaria/Scripts/City/Editor/`**:
  - [UrbanAssetInventory.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/Editor/UrbanAssetInventory.cs), [UrbanAssetImporter.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/Editor/UrbanAssetImporter.cs), [UrbanAssetValidator.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/Editor/UrbanAssetValidator.cs)
  - [ModularCityPreviewWindow.Urban.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/Editor/Modular/ModularCityPreviewWindow.Urban.cs)
- **Testes NUnit (`Assets/Piaaria/Scripts/City/Editor/Tests/`):**
  - [UrbanImportAndCatalogTests.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/Editor/Tests/UrbanImportAndCatalogTests.cs), [SpecialLotTests.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/Editor/Tests/SpecialLotTests.cs), [CourtAssemblyTests.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/Editor/Tests/CourtAssemblyTests.cs), [PlazaAssemblyTests.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/Editor/Tests/PlazaAssemblyTests.cs), [UrbanPlacementTests.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/Editor/Tests/UrbanPlacementTests.cs), [CityDeterminismTests.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/Editor/Tests/CityDeterminismTests.cs)

### 2.2 Scripts e Assets Existentes Modificados
- Núcleo e Tráfego: [CityConfig.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/CityConfig.cs), [CityData.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/CityData.cs), [CityGenerator.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/CityGenerator.cs), [IntersectionBuilder.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/IntersectionBuilder.cs), [TrafficLight.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/TrafficLight.cs)
- Minimapa & Trailer: [MinimapRouteManager.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/UI/MinimapRouteManager.cs), [MinimapPresenter.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/UI/Piaria/Scripts/Runtime/Exceptions/MinimapPresenter.cs), [TrailerStudioProfile.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/TrailerStudio/Runtime/TrailerStudioProfile.cs), [TrailerDirector.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/TrailerStudio/Runtime/TrailerDirector.cs)
- Editor & Studios: [ScaryPartyStudioWindow.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/Pizzeria/Editor/Authoring/ScaryPartyStudioWindow.cs), [ModularCityPreviewWindow.cs](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/Scripts/City/Editor/Modular/ModularCityPreviewWindow.cs)
- ScriptableObjects ativos: [DefaultCityConfig.asset](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/ScriptableObjects/DefaultCityConfig.asset), [City config.asset](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/ScriptableObjects/City/City%20config.asset), [TrailerCityConfig.asset](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/TrailerStudio/Profiles/TrailerCityConfig.asset)

### 2.3 Classes e Padrões Reaproveitados
- `CityGenerator` (pipeline Pass 1–5, `_networkSeed`, `BuildCityNavMesh` / `HandleCityNavMeshReadyForSpawns`, `SpawnPizzeria`), `CityData`, `BlockFiller` (`OBB2D`, `OBBOverlap`, `PlacementResult`), `PolygonUtils` (`IsPointInPolygon`), `ModularLotPlanner`, `IntersectionBuilder`, `TrafficLight`, `RuntimeMeshTracker`, `GlobalStyleController` (`VisualStyleRuntimeConfig`, `VisualSemanticRole`, `VisualCategoryIds`), `MinimapRouteManager`, `MinimapPresenter`, `TrailerStudioProfile`, `TrailerDirector`, `ScaryPartyStudioWindow`, `ModularCityPreviewWindow`.

---

## 3. Inventário de Assets, Materiais e Parâmetros Efetivos

Todos os 13 arquivos de origem tiveram seus hashes **SHA-256** conferidos contra `ScaryParty/Assets/ScaryParty_Expansao_Cidade/CityExpansion_Input/MANIFEST_SHA256.txt` antes da importação:

- **Recuperação de `arvore1.blend1` -> `arvore1.fbx` via Blender 4.5:** o arquivo `arvore1.blend1` (`sha256: 8c695145aa32501e7d21275e5dec96c9054bb789933aab5216988b77e6f40c5a`) foi aberto em headless no **Blender 4.5**, onde a coleção `arvore1` encontrava-se oculta (`layer_collection.exclude`/`hide_viewport`). Após reexibir e centralizar a base do tronco `Cube` em `(0,0,0)`, foi exportado `Assets/Piaaria/Art/City/Urban/SourceModels/Plazas/arvore1.fbx` (`37.740 bytes`, 6 meshes `Cube` + `Sphere`..`Sphere.004`, reimportação verificada com `minZ = -0.000`).

| `propId` | Modelo Fonte | Escala | Rotação Visual | Footprint XZ (m) | Apoio Base XZ (m) |
|---|---|---|---|---|---|
| `court_goal` | `Courts/gol.fbx` | `(1, 1, 1)` | `(0, 90, 0)` | `2.98 x 1.54` | `2.98 x 1.54` |
| `court_fence_solid` | `Courts/grade.fbx` | `(1, 1, 1)` | `(0, 90, 0)` | `2.00 x 0.12` | `2.00 x 0.12` |
| `court_fence_hole_01` | `Courts/grade_furada_1.fbx` | `(1, 1, 1)` | `(0, 90, 0)` | `2.00 x 0.12` | `2.00 x 0.12` |
| `court_fence_hole_02` | `Courts/grade_furada_2.fbx` | `(1, 1, 1)` | `(0, 90, 0)` | `2.00 x 0.12` | `2.00 x 0.12` |
| `plaza_bench` | `Plazas/BANCO.fbx` | `(0.3, 0.3, 0.3)` | `(0, 90, 0)` | `1.90 x 0.90` | `1.90 x 0.90` |
| `plaza_tree_01` | `Plazas/arvore1.fbx` *(de `arvore1.blend1`)* | `(0.75, 0.75, 0.75)` | `(0, 0, 0)` | `3.80 x 4.40` | `1.00 x 1.00` |
| `plaza_tree_02` | `Plazas/arvore2.fbx` | `(0.72, 0.72, 0.72)` | `(0, 0, 0)` | `4.80 x 4.35` | `1.05 x 1.05` |
| `plaza_tree_03` | `Plazas/arvore3.fbx` | `(0.75, 0.75, 0.75)` | `(0, 0, 0)` | `4.10 x 5.40` | `1.05 x 1.05` |
| `street_bus_stop` | `StreetProps/ponto_de_onibus.fbx` | `(0.65, 0.65, 0.65)` | `(0, -90, 0)` | `3.85 x 3.24` | `3.85 x 1.15` |
| `street_bike_rack` | `StreetProps/biicletario.fbx` | `(0.45, 0.45, 0.45)` | `(0, -90, 0)` | `1.98 x 1.10` | `1.98 x 1.10` |
| `street_name_sign` | `StreetProps/placaderua.fbx` | `(0.85, 0.85, 0.85)` | `(0, -90, 0)` | `0.55 x 0.55` | `0.28 x 0.28` |
| `street_traffic_sign` | `StreetProps/placadetransito.fbx` | `(0.85, 0.85, 0.85)` | `(0, -90, 0)` | `0.50 x 0.50` | `0.28 x 0.28` |
| `street_traffic_light` | `StreetProps/semaforo.fbx` | `(0.78, 0.78, 0.78)` | `(0, -90, 0)` | `0.65 x 0.65` | `0.32 x 0.32` |

- **Materiais compartilhados (`Assets/Piaaria/Art/City/Urban/Materials/`):** 15 arquivos `.mat` utilizando shader `ScaryParty/Illustrate Stylized/Opaque` (`guid: c6f0c72450503c54a91b712dadd9458f`, `m_EnableInstancingVariants: 1`) em vez de duplicação por instância.
- **Note sobre Baking de Prefabs e Fallback:** Como `Unity.exe` não foi acionado (`UNITY_EXECUTION=MANUAL_ONLY`), os 13 `PropDef_*.asset` apontam para `sourceModelFallback` (GUIDs determinísticos dos FBXs). Ao abrir o Unity Editor pela primeira vez, `UrbanAssetImporter` (`[InitializeOnLoad]`) cria os `.prefab`s canônicos (`Root -> Visual + Collision + Anchors`) de forma idempotente; enquanto isso, `UrbanPrefabRuntimeFactory` encapsula o FBX em runtime de forma transparente.

### 3.1 `CityConfig`s Atualizados e Parâmetros Efetivos
Todos os 3 `CityConfig`s ativos receberam `enableUrbanExpansion: 1`, `maxSpecialLotBlockShare: 0.2` e vínculos para `UrbanPropCatalog` (`fd965cce5ac52b2046291c6b82d33770`), `DefaultUrbanPropProfile` (`2beca49ccc91de62293e2a4b4f37ad88`), `DefaultCourtProfile` (`2afb5baf3f5e0542ba6a36d33f14132d`) e `DefaultPlazaProfile` (`80b41f48e1f8de5d5b95df2c097fe666`):

- **`DefaultCityConfig.asset`** (Scene `GameScene.unity`): `gridWidth: 3`, `gridHeight: 3`, `streetWidth: 6`, `sidewalkWidth: 3`, `sidewalkHeight: 0.5`, `buildingGenerationMode: 1`.
- **`City config.asset`**: `streetWidth: 10`, `sidewalkWidth: 2`, `sidewalkHeight: 0.15`.
- **`TrailerCityConfig.asset`** (+ `TrailerStudioProfile.enableUrbanExpansion = true`): `streetWidth: 6`, `sidewalkWidth: 3`, `sidewalkHeight: 0.5`.
- **Perfis padrão (`ScriptableObjects/City/Urban/`):**
  - `DefaultCourtProfile`: `targetBlockShare: 0.08`, `minTargetCount: 1`, `minSameTypeDistance: 40`, presets `Court_Small` (`18x10`), `Court_Medium` (`24x14`), `Court_Large` (`32x18`, 2 entradas), módulos de gradil `2.0m`, `solidFenceWeight: 0.78`, `hole1/hole2: 0.11`.
  - `DefaultPlazaProfile`: `targetBlockShare: 0.12`, `minTargetCount: 1`, `minSameTypeDistance: 40`, presets `Plaza_Linear` (`20x10`), `Plaza_Central` (`22x16`), `Plaza_Cross` (`24x18`), `Plaza_Corner` (`16x14`), `walkwayWidth: 2.0`, `minBenches: 2`, `maxBenches: 6`, `minTreeSpacing: 3.5`, `minTreeEntranceClearance: 2.5`.
  - `DefaultUrbanPropProfile` (e variante `UrbanPropProfile_LowDensity`): `densityMultiplier: 1.0` (`0.5` low), `minWalkableSidewalkCorridor: 1.2`, `busStopMinSpacing: 45` (`maxBusStopsPerCity: 14`), `bikeRackMinSpacing: 12` (`maxBikeRacksPerCity: 18`), `maxStreetSignsPerIntersection: 2`, `trafficSignApproachDistance: 10`, `useUrbanTrafficLightVisual: 1`.

---

## 4. Bateria de 120 Seeds, Regressão e Matriz de Validação

### 4.1 Resultado Real — Bateria Pura em `.NET 8.0` (`SeedAuditRunner`)
Executado sobre `Temp\bin\Debug\Assembly-CSharp.dll` com `120` seeds distintas + fixture côncava em L e quarteirão estreito (`8m x 40m`), utilizando `SpecialLotPlanner`, `CourtAssembler.ComputeCourtPlan`, `PlazaAssembler.ComputePlazaPlan`, `StreetNameRegistry.Build`, `UrbanOccupancyMap`, `UrbanPropPlacementSolver.Solve` e `CityGenerationManifest` (assinatura + hash FNV-1a):

| Perfil | Seeds | `streetWidth` / `sidewalkWidth` | Quadras | Praças | Lotes Perimetrais | Bus Stops | Bicicletários | Placas Rua | Placas Trânsito | Tempo (ms) |
|---|---|---|---|---|---|---|---|---|---|---|
| `Small_3x3` | 1–40 | `6m` / `3m` | 40 | 40 | 5.433 | 560 | 720 | 960 | 1.036 | 320 ms |
| `Medium_5x5` | 41–80 | `10m` / `2m` | 80 | 120 | 15.134 | 560 | 0 *(ver nota)* | 2.560 | 2.462 | 888 ms |
| `Large_8x6` | 81–120 | `8m` / `3m` | 160 | 200 | 29.187 | 560 | 720 | 4.720 | 5.453 | 1.833 ms |
| **Total + L-Fixture** | **120 + 1** | — | **280** | **360** | **49.754** | **1.680** | **1.440** | **8.240** | **8.951** | **3.054 ms** |

- **Erros reportados:** `overlap=0`, `determinism=0`, `manifest=0`, `court=0`, `plaza=0`, `featureOff=0` (`L_FIXTURE_LOTS=1` totalmente contido no polígono côncavo; exit code `0`).
- **Razões de skip / rejeição esperadas:**
  - Lotes especiais: `PizzeriaOrReservationConflict=62311` (lotes/arestas conflitando com reserva existente ou quadra), `SpacingConflict=29191` (`minSameTypeDistance = 40m`).
  - `Medium_5x5` (`sidewalkWidth = 2.0m`, espelhando `City config.asset`): acionou `BikeRack_NarrowSidewalk` pois `1.1m` (apoio do bicicletário) + `1.2m` (`minWalkableSidewalkCorridor`) excede `2.0m`, preservando passagem de pedestres. Nos perfis `Small_3x3` e `Large_8x6` (`sidewalkWidth = 3.0m`, espelhando `DefaultCityConfig.asset`), foram posicionados `18` bicicletários por seed (`720` em 40 seeds).
- **CSV completo por seed (scratch da sessão):** `C:\Users\Rubens\.gemini\antigravity\brain\38e28cfd-e33f-479d-b749-1877ba5f7e15\scratch\SeedAuditRunner\seed_audit_120.csv` (`120` linhas).

### 4.2 O que Foi Executado vs. **NÃO EXECUTADO** (`UNITY_EXECUTION=MANUAL_ONLY`)

| Categoria / Teste | Status | Observações |
|---|---|---|
| Compilação `ScaryParty.VisualStyles.Runtime.csproj` | **EXECUTADO — OK (0 erros)** | Compilado via `dotnet build` (`0 Avisos, 0 Erros`). |
| Compilação `Assembly-CSharp.csproj` & `Assembly-CSharp-Editor.csproj` | **EXECUTADO — OK (0 erros)** | Inclui todos os 6 arquivos `*Tests.cs` (`0 Erros`). |
| Planejamento, Determinismo, Reservas, Ocupação e Manifesto (`120` seeds + L-fixture) | **EXECUTADO — OK (`0` erros)** | Runner puro `.NET 8.0` (`SeedAuditRunner`) em `3.054 ms`. |
| Auditoria estática `[MenuItem("Tools/...")]` & `git diff --check` | **EXECUTADO — OK (`93/93`, `0` violações)** | Conforme `unity-tools-menu-organization` e `AGENTS.md`. |
| **Unity NUnit Test Runner (EditMode / PlayMode)** | **NÃO EXECUTADO** | 6 suítes prontas em `Assets/Piaaria/Scripts/City/Editor/Tests/`, aguardando execução manual ou via PowerShell com Editor fechado. |
| **Geração completa em cena Unity + Bake runtime NavMesh** | **NÃO EXECUTADO** | `ValidateUrbanNavigationAfterBake`, travessia IA e entrada em quadras/praças aguardam PlayMode manual. |
| **Multiplayer NGO (Host + Cliente / Late Join)** | **NÃO EXECUTADO** | `_networkUrbanSignature` e `VerifyClientUrbanSignature` implementados; exige teste ParrelSync real. |
| **Tráfego + `TrafficLight.SetupMultiLens` (`Cube.003`/`002`/`001`) em runtime** | **NÃO EXECUTADO** | Semáforos preservam `rng.NextDouble() * 10f`; validação visual dos lentes emissivos e freada no Editor. |
| **VisualStyle Cel-Shaded, Minimapa, Trailer Studio, FPS e Capturas** | **NÃO EXECUTADO** | Nenhuma captura ou métrica de GPU FPS foi medida fora do Editor (nenhum número fabricado). |

---

## 5. Sub-sistemas: Regressão, Rede, NavMesh, Tráfego e Performance

- **Regressão Feature Off (`enableUrbanExpansion = false`):** confirmado zero impacto no planejamento (`featureOff=0` no `SeedAuditRunner`), preservando `CityGenerator` clássico sem criação de `_specialLotsRoot` ou `_urbanPropsRoot`, nem consumo de `System.Random` no semáforo quando desativado.
- **Multiplayer (NGO & Late Join):** `CityGenerator` sincroniza `_networkUrbanSignature` (`NetworkVariable<uint>` calculado por `CityGenerationManifest.ComputeConfigAndCatalogSignature`) junto com `_networkSeed` (servidor -> clientes), realizando `VerifyClientUrbanSignature` em sincronização viva e entrada tardia (*late-join*) e emitindo log explícito em caso de divergência de catálogo/perfil.
- **NavMesh & Acessibilidade:** `CourtAssembler` (vãos `>= 2m` + `EntrancePad` + área interna contínua sem colisor de piso redundante quando `fillBlockGroundInRoadMesh` ativo) e `PlazaAssembler` (passeios nivelados `>= 2m` + árvores com colisor exclusivo no tronco) são executados antes de `BuildCityNavMesh`; `ValidateUrbanNavigationAfterBake` amostra acessos em quadras/praças após o bake.
- **Tráfego (`IntersectionBuilder` + `TrafficLight`):** ao usar `street_traffic_light`, `TrafficLight.SetupMultiLens` vincula `Cube.003` (vermelho), `Cube.002` (amarelo) e `Cube.001` (verde) usando `MaterialPropertyBlock` e mantém o consumo exato do RNG de offset (`rng.NextDouble() * 10f`), sem bloquear veículos ou calçadas.
- **Performance:** materiais compartilhados com GPU Instancing (`m_EnableInstancingVariants: 1`), sombras desabilitadas em props pequenos quando `castShadowsOnSmallProps = false`, hash espacial em grade (`UrbanOccupancyMap`, célula `4m`) para rejeição rápida `O(1)` antes de testes OBB SAT, e limitação explícita por perfil (`maxSpecialLotBlockShare = 0.2`, `maxBusStopsPerCity`, `maxBikeRacksPerCity`).

---

## 6. Como Usar no City Studio e Executar Testes Completos

### 6.1 Passo a Passo no Unity Editor
1. **Abrir a cena e sincronizar prefabs:** abra `GameScene.unity` no Unity Editor (`6000.3.6f1`). Na primeira abertura, o `UrbanAssetImporter` gera os 13 `.prefab`s em `Assets/Piaaria/Prefabs/City/Urban/` (se preferir forçar antes, use `Tools/Scary Party/Setup e Uso Único/Cidade Modular/Importar e Sincronizar Conteúdo Urbano`).
2. **Conferir `CityConfig`:** selecione [DefaultCityConfig.asset](file:///c:/Users/Rubens/Documents/GitHub/ScaryParty/ScaryParty/Assets/Piaaria/ScriptableObjects/DefaultCityConfig.asset) (ou o `CityConfig` da cena) e confirme `enableUrbanExpansion = true` e os 4 assets urbanos atribuídos.
3. **Scary Party Studio:** abra `Tools/Scary Party/Scary Party Studio` -> vá em **Estúdios -> Cidade e Expansão Urbana** para acionar o pipeline da cidade, ou em **Conteúdo -> Cidade —*** para CRUD completo de `UrbanPropCatalog`, `UrbanPropDefinition`, `UrbanPropProfile`, `CourtProfile` e `PlazaProfile`. Use **Diagnóstico -> Validar conteúdo urbano** (ou `Tools/Scary Party/Uso Comum/Cidade/Validar Conteúdo Urbano`).
4. **Wizard Modular da Cidade:** abra `Tools/Scary Party/Wizards/Cidade/Cidade Modular (Painel de Controle)`:
   - **Cidade / Lotes (Quadras/Praças) / Catálogo Urbano / Distribuição:** ajuste densidades, zonas, pesos e presets ou selecione uma seed específica; use os botões para gerar, regenerar com **mesma seed**, ou limpar a cidade.
   - **Preview Urbano:** visualize um lote isolado (quadra ou praça) em 3D via `PreviewRenderUtility` com gizmos de entrada e área útil antes de regenerar a cidade inteira.
   - **Auditoria:** gere o manifesto determinístico (`CityGenerationManifest`), compare duas execuções da mesma seed (`ManifestHashHex`), inspecione contagens/rejeições e exporte o resumo em Markdown.
5. **Validar em PlayMode:** rode PlayMode em `GameScene.unity`, caminhe dentro de quadras e praças, verifique placas de rua/trânsito, abrigos/bicicletários, semáforos A/B com lentes emissivas, entrega de pizza, moto, Minimapa (marcadores verde `Praça` e ciano `Quadra` + toggle **"Ruas"** em tela cheia) e sessão Host + Cliente via ParrelSync.

### 6.2 Comandos Reproduzíveis (EditMode / PlayMode CLI — Somente com Unity Editor Fechado)
```powershell
$UnityExe = "C:\Program Files\Unity\Hub\Editor\6000.3.6f1\Editor\Unity.exe"
$ProjectPath = "c:\Users\Rubens\Documents\GitHub\ScaryParty\ScaryParty"
$ReportDir = "$ProjectPath\Reports\CityExpansion"
New-Item -ItemType Directory -Force -Path $ReportDir | Out-Null

# 1. Testes unitários EditMode (import, reservas, quadras, praças, placement, determinismo 100+ seeds)
& $UnityExe -batchmode -nographics -projectPath $ProjectPath -runTests -testPlatform EditMode -testFilter "ScaryParty.City.Editor.Tests" -testResults "$ReportDir\editmode_city.xml" -logFile "$ReportDir\editmode_city.log"

# 2. Smoke PlayMode na cena real (requer ambiente gráfico; remover -nographics se renderizando shaders)
& $UnityExe -batchmode -projectPath $ProjectPath -runTests -testPlatform PlayMode -testResults "$ReportDir\playmode_city.xml" -logFile "$ReportDir\playmode_city.log"
```

---

## 7. Notas Residuais e Blockers Conhecidos
1. **Arquivos locais de staging preservados:** os diretórios pré-existentes não rastreados do usuário (`Assets/ScaryParty_Expansao_Cidade/`, `Assets/Piaaria/Prefabs/City/ScaryParty_Expansao_Cidade*`, `Assets/PLANO_EXECUCAO_CIDADE (1).md`) permaneceram intactos conforme `AGENTS.md`.
2. **Geração dos 13 `.prefab`s canônicos:** automatizada no `[InitializeOnLoad]` ao abrir o Editor; até lá o runtime opera normalmente pelo fallback de `UrbanPrefabRuntimeFactory`.
3. **Execuções pendentes de L2/L3:** NUnit dentro do Unity Editor, NavMesh runtime com NPCs/moto, ParrelSync (host + cliente + late-join) e medição de FPS em cena real dependem de execução manual autorizada pelo usuário.
