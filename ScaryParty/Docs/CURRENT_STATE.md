# Estado Atual do Projeto — ScaryParty

## Em validação — estruturas e showcase (2026-11-30)

- Branch `feat/city-presets-showcase`: catálogo opcional de peças/presets, edição na aba Estruturas do Builder, normalização de arte e materiais pelo preset ativo, geração opt-in em parcelas modulares e props com física autoritativa por proxy NGO registrado.
- Showcase em cena dedicada, preparação oculta por seed, oito etapas, câmera automática e captura opcional de uma lista via Recorder.
- Setup gera assets pelo Editor; nenhum novo preset foi ativado nos CityConfigs existentes. Validação estática concluída; compilação Unity, NUnit, Host + Client e captura ainda não executados. Uso, limites e checklist: [CityStructuresShowcase.md](CityStructuresShowcase.md).

**Última Revisão:** 28/11/2026
**Branch Atual:** `main` (Expansão Procedural da Cidade + Pizza Studio 2.0 + Blindagem `[E]`/NetworkPrefabs)
**Último Bloco Concluído:** **Expansão Procedural da Cidade (`Assets/Piaaria/Scripts/City/{SpecialLots,UrbanProps}`, `Art/City/Urban/`, `ScriptableObjects/City/Urban/`): importação verificada dos 13 modelos urbanos (incluindo recuperação de `arvore1.fbx` via Blender 4.5), reserva determinística de quadras e praças, mobiliário de calçada com mapa de ocupação, semáforo multilentes, manifesto FNV-1a + sincronização NGO, minimapa, trailer, extensão Odin no Studio e bateria de 120 seeds validada em `.NET` (`0` erros), integrada com Pizza Studio 2.0 e blindagem de interações `[E]`/NavMesh.**
**Encaixes nas costas (01/12/2026, branch `fix/armory-combat-integration`):** Attachment Studio ganhou contexto Costas e atalhos para escopeta/mochila. Perfis só substituem os encaixes legados após Salvar; runtime preserva identidade, materiais e efeitos da mochila. Prévia e montagem usam a mesma normalização. Validação Unity/host-cliente pendente; roteiro em [ArmoryIntegration](Experience/ArmoryIntegration.md).

**Pipeline de Renderização:** Universal Render Pipeline (URP) com Cel Shading / Toon Shader



**Ferramenta externa (28/11/2026):** `Tools/AnimationStudio/` adiciona inspeção de rigs/pesos via Blender, publicação versionada de GLB e visualizador WebGL local com comparação A/B e timeline. Não altera a Unity; validação local Blender/WebGL pendente. Consulte [README](../../Tools/AnimationStudio/README.md).
---

## 1. Visão Geral dos Módulos

| Módulo | Caminho Principal | Status | Descrição Sumária |
|---|---|---|---|
| **Pizzeria** | `Assets/Piaaria/Scripts/Pizzeria/` | Implementado (L2 pendente) | Bancadas de preparo, mesas/cadeiras com animação de sentar, ciclo de noites (`NightCycleService`), quadro de comandas, mochilas danificáveis e posse autoritativa (`TransferService`). |
| **City** | `Assets/Piaaria/Scripts/City/` | Implementado (L2 pendente) | Cidade procedural, módulos com porta dupla `J = 4m / 2 slots`, lotes especiais determinísticos (quadras e praças), mobiliário urbano + nomes de rua, semáforos multilentes e manifesto/assinatura NGO. |
| **Combat / Player** | `Assets/Piaaria/Scripts/Weapons/`, `Scripts/Player/` | Implementado (L2 pendente) | Rack de armas (Pistola 1 mão / Escopeta 2 mãos), `PlayerHealth` (100 HP + auto-resgate 10s), `PracticeTargetDummy`, interação e reparo da mochila (`[F]` 3s). |
| **Navigation** | `Assets/Piaaria/Scripts/Navigation/` | Funcional | Geração dinâmica de NavMesh para NPCs, clientes e pedestres (incluindo recuo à buzina). |
| **Network (NGO)** | `Assets/Piaaria/Scripts/Network/`, `Pizzeria/Network/` | Implementado (L2 pendente) | RPCs autoritativos em `PizzeriaCommandHandler` (armas, combate, dano à mochila, noites, recuperação e moto/buzina) e replicação em `PizzeriaNetworkState`/`NetDtos`. |
| **UI / Minimap** | `Assets/Piaaria/Scripts/UI/`, `UI/Piaria/` | Implementado (L2 pendente) | `LoadingScreen` opaca (Prancheta 10), `ProfileEditor` compartilhado (Lobby/Sala), HUD limpa e responsiva (`.layout-compact`/`.layout-wide`), Pausa com controles por contexto, Intermissão com `ScrollView` e `UIToolkitTweenService`. |
| **VisualStyles / Lighting** | `Assets/Piaaria/Scripts/VisualStyles/`, `Scripts/Lighting/`, `Shaders/` | Implementado (validação manual pendente) | Modos A/B/C na `GameScene` original, shaders próprios `ScaryParty/Illustrate Stylized/*`, ciclo Dia/Noite, zonas da pizzaria, iluminação da cidade e contratos B0–B3. |
| **Editor / Tools** | `Assets/Piaaria/Scripts/Editor/`, `Tests/Editor/` | Funcional / L2 pendente | Wizards Odin/Editor organizados sob `Tools/Scary Party/` (`ScaryPartyStudioWindow`, `ModularCityPreviewWindow` + abas urbanas), testes `OvernightExperienceTests.cs`, `ModularCityTests.cs` e 6 suítes urbanas em `City/Editor/Tests/`. |

---

## 2. O que Está Funcional
- **Marco M1 — Auditoria e Reparos de Base (Implementação Concluída — Validação Pendente):**
  - Revalidação de `A01–A12` e investigação dos 4 relatos principais documentadas em `Docs/Release/Reports/M1_Relatorio.md`, `Docs/Release/STATUS.md` e `Docs/Release/TEST_MATRIX.md`.
  - **A01 (Disparo semiautomático e trava pós-modal):** `WeaponBase.isAutomatic` (padrão `false`), `WeaponController.IsCurrentWeaponAutomatic`, disparo por borda (`_wasFirePressed`) e `_requireFireRelease` + limpeza de `aim`/`fire` em `WeaponInputHandler.cs`.
  - **A07 (Travessia indevida de NPCs):** `CustomerNpcView.cs` tenta reinserção no NavMesh (`NavMesh.SamplePosition` + `Warp`) antes de qualquer fallback e bloqueia movimento através de obstáculos via `Physics.Linecast`.
  - **A09 (Retorno seguro de utensílios ao ToolRack):** `PizzeriaState.ToolRackStationId` populado por `PizzeriaRoot`, utilizado em `NightCycleService.ClearTransientNightEntities` e `PlayerLifecycleBridge` sem colisão de slots; coberto em `OvernightExperienceTests.cs`.
- **Plano Noturno Revisão 2 (Fases 0–7 — código e estática compilados):**
  - Correções base `A01–A16` (separação servidor/cliente no lobby + `PizzeriaSceneLoadingCoordinator`, validação de posse do Host `clientId==0` no `TransferService`, barras de estação sem offset fixo, mesa/cadeira + animação discreta de sentar, fachada `J=4m/2 slots` + ocupação por intervalo, trânsito e cruzamentos sincronizados por `ServerTime`).
  - Ciclo de noites (`O5`, metas N1/N2/N3, derrota operacional por `NightEarnedRevenue < NightRevenueGoal` e retry por snapshot), quadro de comandas (`O7`), HUD e dicas contextuais (`O1/O2/O8`), menu de pausa + recuperação de personagem/moto (`O3/O20`), combate base + mochila danificável (`12B`) e moto lateral com buzina (`MOTO` + `O13`).
- **Correções de Sessão Relay/WSS, Animações Remotas, ESC & Otimização de Rede (NGO):**
  - `UIFeedbackService.Awake()` corrigido para verificar `audioSource == null` antes de `AddComponent<AudioSource>()` (evitando `MissingComponentException` em `MainGameUI`).
  - `UnityTransport` em `LobbyScene.unity`, `LobbyManager.cs` e `NetworkAutoStart.cs` configurado com `MaxPacketQueueSize >= 2048` e `MaxPayloadSize >= 32768`, eliminando desconexões `Receive queue is full (128)` sob Relay WSS.
  - `UIModalStack.cs` e `PauseEscapeMenuPresenter.cs` blindados contra fechamento no mesmo frame, perda de foco sem pilha, navegação ESC de subpainéis de volta ao menu principal e clique acidental em `"Sair da Partida"` (agora exige subpainel de confirmação e guarda de `0.15s`).
  - Animações remotas restauradas e filtradas (`ThirdPersonController` estimando locomoção remota + `MotionSpeed = 1f` em Idle + cache local, `OwnerNetworkAnimator` vinculando `CharacterVisualController.Animator` com `AlwaysAnimate` e desativando sync de parâmetros contínuos, `CustomerNpcView` medindo deslocamento em aproximação/fallback).
  - Redução de tráfego NGO: `PlayerArmature.prefab`/`PlayerState` com `UseUnreliableDeltas` + compressão half-float/quaternion e thresholds maiores; `ReplicationProjector`/`NetDtos`/`ProcessingService`/`PizzeriaRoot` com tolerâncias maiores e `PublishedRevision` condicionado a mudanças reais; `PlayerInteraction` heartbeats a `0.30s`; `TrafficManager` e `DeliveryMotorcycleController`/`PizzeriaCommandHandler` em RPCs `Unreliable` quantizados/sob delta; `DemandDirector` convertido para `MonoBehaviour`.
- **Ciclo da Pizzaria e Bancadas (Interação, Preparo e Montagem):**
  - **Validação de Alcance Multislot:** `PizzeriaCommandHandler.IsStationWithinReach` expandido para verificar a posição exata do slot alvo, todos os slot anchors e os colliders da bancada (via ponto mais próximo), eliminando rejeições indevidas de distância (`> 6.5m`) em mesas e balcões modulares longos.
  - **Desobstrução de Raycast e Mira de Bancada:** `PlayerInteraction.HandleRaycast` ajustado para não truncar `maxReach` quando o colisor atingido pertencer a um interagível ou posto de trabalho (`StationWorkpostTarget`), permitindo que tábuas e ingredientes sem colisor sejam detectados; `ResolveInteractableFromHits` flexibilizado para resolver o slot mais próximo (até 2m) em estações vinculadas a 3D em vez de bloquear com `blockedByBoundStationBody`.
  - **Redirecionamento Inteligente de Slots e Prompts:** `StationView.TryPickOrPlace`, `StationView.InteractPrompt` e `PrepStation.InteractPrompt` agora redirecionam ações de coleta `[E]` ou montagem `[F]` para slots ocupados da mesma bancada caso o cursor esteja ligeiramente deslocado sobre um slot vazio.
  - **Liberação Confiável do Bloqueio de Câmera [F] & Blindagem de Interação [E] em Build:** `PlayerInteraction.UpdateTrackedWork` detecta a remoção do slot de `StationSlots` no término do processo no servidor, liberando imediatamente o look lock e o estado de trabalho sem prender o jogador; `PlayerInteraction` protege leituras legadas sob `ENABLE_LEGACY_INPUT_MANAGER`, restaura cursor lock ao clicar na janela (`GameplayInputGate.TryRelockGameplayCursor`), `ManagementBoardStation` reabre a preparação em `PreparingNextNight`, singletons de comandos ignoram `__City__` estático e `Assets/Piaaria/DefaultNetworkPrefabs.asset` está sincronizado com os 26 prefabs de rede.
- **Geração da Cidade e Expansão Urbana:** Construção procedural determinística através de `DefaultCityConfig.asset` (`enableUrbanExpansion = 1`), `SpecialLotPlanner`/`SpecialLotGenerator` (quadras `CourtAssembler` e praças `PlazaAssembler`), `StreetNameRegistry` + `UrbanOccupancyMap` + `UrbanPropPlacementSolver`, semáforo multilentes em `TrafficLight.SetupMultiLens`, assinatura de rede `_networkUrbanSignature` + `CityGenerationManifest` e abas urbanas em `ScaryPartyStudioWindow` / `ModularCityPreviewWindow`. Relatório completo e métricas de 120 seeds em `Docs/Release/RELATORIO_EXPANSAO_CIDADE.md`.
- **Minimapa:** Rastreamento dinâmico da câmera do jogador com culling mask apropriada, marcadores de `Praça`/`Quadra` e toggle `"Ruas"` em tela cheia (`MinimapPresenter`).
- **Ferramentas de Menu & Pizza Studio 2.0:** Organização de itens de menu sob `Tools/Scary Party/` conforme padrão `unity-tools-menu-organization` (incluindo `Game Feel Studio` em `Wizards/Visuals`); `PizzaVisualPreviewWindow` (`Pizza Studio 2.0`), `IngredientUnifiedEditor`, `IngredientDef.pizzaVisualPrefab` e `PizzaVisualCatalog` integrados e sincronizados com persistência em `Resources/PizzaVisualCatalog.asset`, campos 3D (`unitPrefab`, escala/rotação/offset) e controles completos para todos os modos de `PizzaPlacementMode`.
- **Sistema de Game Feel e Animações Cartoon (`Presentation/Feedback`, `Editor/GameFeel`, `UI/Piaria`):**
  - Arquitetura desacoplada da lógica de rede (`GameFeelTypes`, `GameFeelSettings`, `GameFeelProfile`, `GameFeelVisualPivot`, `GameFeelPresenter`, `GameFeelNetworkBridge`) com presets `Suave`/`Cartoon`/`Sloppy`/`Reduzido`, sincronização com `UIToolkitTweenService.ReduceMotion` e janela `Game Feel Studio`.
  - Pivôs cosméticos isolados em `ItemVisualWrapper` (`PosePivot -> CosmeticPivot -> VisualInstance`), animações por processo em `KitchenProcessEffects` e `PizzaVisualComposer`, proteção contra concorrência em `OvenTransferVisualizer` e pulso seguro de forno em `OvenStation`.
  - `PhoneRinger` e `TicketSheetView` migrados para `MaterialPropertyBlock`; `BackpackVisualizer` com `CosmeticPivot` + sway de carga; reações corporais seguras + LOD (`<= 20m`) em `CharacterVisualController`/`CustomerNpcView`; emissores 3D pooled em `PizzeriaSoundManager`; unificação de callbacks Pointer/Focus em `UIFeedbackService`.
- **Iluminação Cartoon e Estilos Visuais (Solução A + Contratos B0–B3):**
  - **Modos A/B/C:** `VisualStyleRuntimeConfig` separa rota (`Original` vs `CelShadedVariant`) de `VisualApplicationMode`; Modo A pré-visualiza em PlayMode sem alterar `GameScene.unity`, Modo B salva padrão com backup e rollback seletivo (`OriginalGameSceneStylePersistence`), Modo C gera variante protegendo alterações locais.
  - **Shaders Próprios e Troca ao Vivo:** `ScaryParty/Illustrate Stylized/*` (incluindo `IllustrateScreenSpaceOutline.shader` plane-invariante `1/Z`, normal cardinal e color edge sem conflito de `#pragma`/keywords) com Forward+ `_CLUSTER_LIGHT_LOOP` Additional Lights, faixas toon completas `[0..1]`, controle de contraste/teto em `StylizedFrag`, zonas (`_InteriorZoneFillColor`/`_Weight`), ganchos B1 e `_SP_DebugLightingView`.
  - **Dia/Noite, Pizzaria, Cidade e Rede:** `TimeOfDayLightingDirector` (17h/19h/22h/02h), `PizzeriaLightingController` (zonas e `LightShadows.None` em Point Lights), `CityLightingDirector` + `StylizedLightPool`, `NetworkTimeOfDayState` e `LightingReadyGate` (controle manual de horário consolidado na aba `Mundo e Iluminacao` do `PlaytestDebugController`).
- **Eventos, Loja, Balanceamento e Central de Playtest (Fases B0–B6 + B5.1 Revisada):**
  - **Fonte Única & Wizard Odin:** `RunBalancingCatalog.asset` (`RunBalancingCatalog`, `RunBalancingSnapshot`, `RunDescriptionFormatter`, `RunBalancingValidator`, `RunBalancingMigrationRunner`) e Wizard de 8 abas em `Tools/Scary Party/Wizards/Pizzaria/Eventos, Loja e Balanceamento`.
  - **Runtime, Preparação Pré-Noite 1 & UI Replicada:** Consumidores reais em `MonsterPopulationDirector` (`blood_moon`), `MonsterNpcController` (`vampire_attack`), `DemandDirector` (`heavy_rush`/paciência), suprimentos base explícitos `1/3/4` com rejeição por estoque cheio, `TargetNightNumber` + votação multi-estágio (`Hindrance`, `Opportunity`, `Event`) e DTOs replicados (`NetRunVoteOptionDto`, `NetRunShopOfferDto`) em `RunPreparationPresenter` / `OperationsHubPresenter`.
  - **Preset `NoiteDeTeste` e Central Odin no Inspector:** Preset selecionável `NoiteDeTeste.asset` (`UnlimitedShiftTime=true`, HUD `SEM LIMITE`, regras/timers não-relógio ativos); overlays `[F8]` e `[F6]` desativados no GameView; `[Debug] Central de Playtest` (`PlaytestDebugController` com 8 abas Odin) instalado em `GameScene.unity` e `GameScene_CelShaded.unity` (atalho `Tools/Scary Party/Uso Comum/Pizzaria/Selecionar Central de Playtest (Inspector)`), operando apenas para o Host em PlayMode no Editor em qualquer preset, com checkpoints `PrePreparation`/`NightStart`, `RebaseRelativeDeadlines`, expediente separado de iluminação e `IsForcedDebugOutcome`. Relatório completo em `Docs/Release/Reports/WIZARD_EVENTOS_LOJA_BALANCEAMENTO.md`.
- **Funcionários Contratados (Balconista/Pizzaiolo) e Porta do Balcão (Implementado — L2 pendente):**
  - `EmployeeAgentController` e `EmployeePopulationDirector` usando a mesma base de modelo/animações (`CharacterVisual` + `CharacterVisualController`), com navegação estrita no piso (`autoTraverseOffMeshLink = false`, amostragem radial no piso em `TrySampleFloorNavMesh` e `NavMeshObstacle` nas bancadas/equipamentos).
  - `CounterPassageDoorController` em `StationDoorPresenter.cs` / `CustomerSpawner.cs` abrindo e fechando automaticamente a portinhola do balcão (`abertura*`) quando qualquer jogador ou NPC contratado se aproxima.
  - Balconista (`TickCashier`) atendendo clientes e chamadas no `PhoneStation` com interação rápida seguida de cooldown decrescente por nível e barra 3D (`StationProgressBar` + `NetEmployeeDto.WorkStep`/`ActionProgressPercent`).
  - Pizzaiolo exibindo etapa e progresso acima da cabeça, com o pedido em andamento oculto do quadro (`TicketBoardStation`, `TicketBoardPresenter`) e inspecionável mirando no pizzaiolo e pressionando `[E]` (`IInteractable` -> `TicketModalPresenter`).

---

## 3. O que Está Parcial ou em Desenvolvimento
- **Estabilidade Multiplayer em Conexões Instáveis:** Requisitos de validação contínua para sincronização de estados de clientes que entram com a partida em andamento (late-joiners), agora incluindo `NetworkTimeOfDayState`.
- **Padronização Visual Cel-Shaded e Game Feel:** Código C#, shaders (`IllustrateStylizedCore.hlsl` e `IllustrateScreenSpaceOutline.shader`), sistema de Game Feel, perfis `.asset` e materiais calibrados e compilando em `dotnet build`; falta validação visual/tátil em PlayMode (incluindo *late-joiner* via ParrelSync) e execução dos testes EditMode/PlayMode no Unity Editor aberto (`Docs/GameFeel/Validation.md`).
- **Contratos Futuros (Solução B):** Interfaces e stubs B0–B3 (`LightingFeatureRegistry`, ganchos AO/Emissão B1, `FixedInteriorLightingData` B2) ativos com fallback seguro para Solução A; baking futuro fora deste escopo.
- **NPCs e Entregas:** Mecânica de entrega nas portas de clientes pela cidade em fase de polimento de rotas de IA.

---

## 4. Principais Pontos de Entrada
- **Cena Principal de Jogo:** `ScaryParty/Assets/ThirdParty/StarterAssets/ThirdPersonController/Scenes/GameScene.unity` (canônica com suporte a Modo A/B) e variante `ScaryParty/Assets/Piaaria/Scenes/GameplayVariants/GameScene_CelShaded.unity`.
- **Wizard de Estilos & Iluminação:** `Tools/Scary Party/Wizards/Visuals/Global Cel Shading Wizard` (`GlobalCelShadingWizard.cs`).
- **Gerador da Cidade:** `ScaryParty/Assets/Piaaria/Scripts/City/CityGenerator.cs`.
- **Prefab Central da Pizzaria:** `ScaryParty/Assets/Piaaria/Prefabs/Pizzeria/` (`PizzeriaModular_Manual.prefab` ativo no fluxo modular, `PizzeriaModular_CelShaded.prefab` variante cel-shaded e `PizzeriaPrefab.prefab` legado/fallback).
- **Configuração da Cidade:** `ScaryParty/Assets/Piaaria/ScriptableObjects/DefaultCityConfig.asset`.

---

## 5. Riscos Identificados e Cuidados
1. **Concorrência de Arquivos Unity:** O Editor da Unity não deve ser aberto concorrentemente via linha de comando (`-batchmode`), sob risco de travamento de locks em `Library/`.
2. **Preservação de GUIDs:** Alterações em prefabs e assets da pizzaria devem preservar rigorosamente os arquivos `.meta`.
3. **Multiplayer Local vs Remoto:** Validações de rede requerem execução de múltiplos clientes via ParrelSync (`ScaryParty_clone_0`), não apenas simulação no PlayMode local.

---

## 6. Links Úteis
- [Índice Geral de Documentação](INDEX.md)
- [Checklist da Pizzaria](Pizzeria/Checklist.md)
- [ADR-0001: Política de Execução Manual e Regras do Agente](Decisions/ADR-0001-politica-execucao-manual-e-agentes.md)
- [Auditoria de Headless](AgentOperations/HEADLESS_AUDIT.md)

## Cadastro guiado de ingredientes — 28/11/2026

O Wizard de Conteúdo abre criação e edição de ingredientes em seis passos, com registro de perfis, processos, bancadas e estoque na configuração selecionada. A aba de processos oferece acesso ao mesmo fluxo. IDs novos são automáticos, poses existentes são preservadas e erros de salvamento restauram os assets tocados. O visual de ingrediente sem perfil específico usa o prefab da definição. Validação sintática e diff realizadas. Compilação e interação no Unity Editor pendentes.

O passo **Na mão** abre o Attachment Studio com rascunhos separados para cada estágio e permite ajustar as duas mãos nas duas perspectivas antes da gravação final.

O cadastro guiado centraliza FBXs de ingredientes cujo centro visual dista da origem mais que a maior dimensão do modelo. A prévia e o salvamento reutilizam um prefab com a correção de posição. Para atualizar um cadastro existente, abra o ingrediente e use **Revisar e salvar → Salvar e conectar tudo**.

## Arena de inimigos (29/11/2026, branch de teste)
Sete modelos com 13 takes cada, arena local com Odin e controlador real de monstros. Preparar pelo menu Tools/Scary Party/Inimigos. FBXs reimportados e inspecionados no Blender 5.3; Unity/PlayMode pendente. Consulte [EnemyArena.md](EnemyArena.md).
