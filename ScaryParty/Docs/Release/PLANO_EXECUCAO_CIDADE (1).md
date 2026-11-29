# ScaryParty — Expansão procedural da cidade

**Plano de execução para Antigravity | Branch de referência: `main` | Base da auditoria: `8c82ae2d`**

## 0. Objetivo e contrato de entrega

Integrar os 13 arquivos fornecidos ao gerador real da cidade: quadras esportivas, praças e mobiliário de rua. A cidade deve continuar procedural, determinística por seed e compatível com multiplayer, entregas, monstros, veículos, minimapa, iluminação e Trailer Studio. Reaproveitar o sistema modular existente e o Wizard geral com Odin. Não criar uma cena paralela de demonstração como substituto da integração.

O plano é executável em fases, não uma autorização para reescrever o projeto. Trabalhar na branch atual após confirmar que é a `main` solicitada; não trocar branch, apagar alterações locais, fazer reset, force push ou sobrescrever trabalho alheio. Fazer commits locais pequenos e descritivos; não fazer push automaticamente sem autorização. Revalidar a arquitetura no HEAD atual: os caminhos e métodos abaixo são os identificados na auditoria anterior, não garantias de que permanecem idênticos. Preservar assets originais, referências GUID e cenas já existentes. Priorizar conteúdo funcional antes de melhorias opcionais, dada a entrega próxima.

### Definition of Done

- Quadras e praças aparecem na cidade real quando o perfil está habilitado e existem lotes válidos; nenhum objeto é forçado em espaço incompatível.
- Os cinco modelos de rua aparecem conforme regras, e o semáforo usa a lógica de trânsito já existente.
- Sem bloqueio de pizzaria, portas, entregas, faixas, calçadas, spawn, rotas ou muralhas; acessos válidos e colisores adequados.
- Mesma seed + mesma configuração/catalog version produzem o mesmo manifesto lógico no host, clientes e late join. Desabilitar os novos sistemas mantém comportamento legado (teste de regressão).
- Wizard com CRUD, dropdowns, tooltips, previews reais e auditoria. Assets e configurações persistentes, sem duplicação na reexecução.
- Testes automatizados, validação Unity real quando disponível e relatório de resultados, incluindo falhas e limitações. Não declarar sucesso sem evidência.

## 1. Preparação e localização dos arquivos

Extrair o ZIP **na raiz do repositório** (a pasta que contém `.git` e a pasta do projeto Unity `ScaryParty/`). O ZIP cria `CityExpansion_Input/`, fora de `Assets`, com o plano, prompt, manifesto e fontes. Caso o repositório tenha outra estrutura, localizar `ProjectSettings/ProjectVersion.txt` e ajustar o destino. Não importar o pacote inteiro para `Assets`.

| Categoria | Arquivo original | Uso |
|---|---|---|
| Courts | `gol.fbx` | Dois gols opostos |
| Courts | `grade.fbx` | Segmento de perímetro |
| Courts | `grade_furada_1.fbx` | Variante, função a confirmar |
| Courts | `grade_furada_2.fbx` | Variante, função a confirmar |
| Plazas | `arvore1.blend1` | Backup de Blender, recuperar e exportar |
| Plazas | `arvore2.fbx` | Árvore variante 2 |
| Plazas | `arvore3.fbx` | Árvore variante 3 |
| Plazas | `BANCO.fbx` | Banco |
| StreetProps | `ponto_de_onibus.fbx` | Abrigo/ponto de ônibus |
| StreetProps | `semaforo.fbx` | Visual de semáforo funcional |
| StreetProps | `biicletario.fbx` | Bicicletário (nome original com erro preservado) |
| StreetProps | `placaderua.fbx` | Identificação de rua |
| StreetProps | `placadetransito.fbx` | Sinalização de trânsito |

### Inventário verificado no Blender 4.3.2

Os 13 originais conferem com o SHA-256. Os 12 FBX abriram com o importador padrão. A tabela mede a caixa alinhada aos eixos da cena Blender, reunindo os oito cantos transformados do bounding box de cada objeto mesh. As unidades são as da cena importada. Usar os limites locais do wrapper final na Unity para calcular ocupação.

| Modelo | Meshes | X | Y | Z (altura) |
|---|---:|---:|---:|---:|
| gol.fbx | 2 | 1.544 | 2.978 | 2.033 |
| grade.fbx | 1 | 0.025 | 2.0 | 3.003 |
| grade_furada_1.fbx | 1 | 0.025 | 2.0 | 3.003 |
| grade_furada_2.fbx | 1 | 0.025 | 2.0 | 3.003 |
| BANCO.fbx | 5 | 3.011 | 6.332 | 6.636 |
| arvore2.fbx | 2 | 6.677 | 6.035 | 8.372 |
| arvore3.fbx | 6 | 5.442 | 7.206 | 7.578 |
| biicletario.fbx | 2 | 2.448 | 4.395 | 2.277 |
| placaderua.fbx | 2 | 1.406 | 1.368 | 3.785 |
| placadetransito.fbx | 2 | 0.176 | 1.218 | 3.785 |
| ponto_de_onibus.fbx | 3 | 4.983 | 5.868 | 4.971 |
| semaforo.fbx | 5 | 0.753 | 0.764 | 6.539 |

- **Banco.** Revisar os cinco objetos, identificar assento e apoios com o personagem ao lado e ajustar o filho visual. Só liberar a variante quando a altura do assento, a frente e o acesso forem confirmados.
- **Grades e gol.** O comprimento do módulo de grade está no eixo Y do Blender e mede 2 unidades. Usar anchors nas extremidades do prefab convertido para contar segmentos e orientar o gol pela abertura. As três grades têm o mesmo envelope.
- **Abrigo.** O conjunto contém banco, placa e toldo. Medir separadamente a área dos apoios e a projeção da cobertura antes de aceitar uma posição na calçada.
- **Semáforo.** Há cinco meshes, incluindo o poste e três peças pequenas de dimensões iguais. Mapear as lentes pela posição e estado visual no prefab. Verificar vermelho, amarelo e verde nos dois grupos.
- **Árvore 1.** A descompressão revelou o cabeçalho `BLENDER17-01v0503`. O Blender 4.3.2 recusou a abertura. Preservar o backup e tentar a exportação em Blender compatível com 5.3. Distribuir as variantes 2 e 3 enquanto a primeira aguarda validação.

Destino proposto (adaptar à organização real sem mover assets existentes):

```text
ScaryParty/Assets/Piaaria/Art/City/Urban/
  SourceModels/Courts/
  SourceModels/Plazas/
  SourceModels/StreetProps/
  Prefabs/Courts/
  Prefabs/Plazas/
  Prefabs/StreetProps/
  Materials/
  Textures/
ScaryParty/Assets/Piaaria/ScriptableObjects/City/Urban/
ScaryParty/Assets/Piaaria/Scripts/City/SpecialLots/
ScaryParty/Assets/Piaaria/Scripts/City/UrbanProps/
```

Não renomear arquivos originais dentro do staging; usar nomes canônicos nos prefabs (`Urban_BicycleRack`, `Urban_Tree_01`, etc.). Não commitar cópias redundantes do staging e dos modelos importados; versionar fontes necessárias em `Assets` e seus `.meta` conforme política do projeto. Não commitar Library, Temp, Logs ou builds. Se houver Git LFS, respeitar `.gitattributes`.

## 2. Fase 0 — preflight, auditoria e baseline

1. Executar `git status --short`, `git branch --show-current`, `git log -1 --oneline` e verificar o estado dos arquivos, LFS, versão Unity, pacotes URP, Netcode, Odin, VisualStyles e Navigation. Não iniciar se houver conflito com alterações do usuário nos mesmos arquivos; relatar e preservar.
2. Ler integralmente `CityGenerator`, `CityConfig`, `CityData`, `StreetGridGenerator`, `BlockFiller`, `PolygonUtils`, `PizzeriaPlacementSolver`, `CityBlockGroundMesher`, `UnifiedRoadMesher`, `DeliveryPointPlacer`, `IntersectionBuilder`, `TrafficLight`, `IntersectionTrafficController`, `PedestrianCrossing`, `TrafficManager`, `CityPopulationDirector`, `CityGraphPathfinder`, `NavigationWorldManager`, `ModularLotPlanner`, `ModularBuildingAssembler`, `ModularCityPreviewWindow` e o Wizard geral mais recente. Mapear minimapa, Trailer Studio, visual styles, iluminação e testes por busca real no projeto.
3. Identificar os CityConfig realmente usados na cena de gameplay, offline, trailer e presets; não assumir que todo SO é ativo. Conferir referências, layers, collider masks, NavMesh agents, reserva da pizzaria, geração de muralhas, RNG e limpeza.
4. Registrar baseline com seed fixa (ex.: 12345), perfis pequeno/médio/grande quando existentes, contagem de ruas/prédios/entregas e posição da pizzaria. Registrar tempo de geração, tempo de NavMesh, frame time CPU/GPU e objetos/renderers/colliders/triângulos quando ferramentas disponíveis. Guardar screenshots e manifesto lógico antes da mudança. Se editor indisponível, registrar exatamente o que não foi medido.
5. Localizar Unity Editor da versão correta. Não abrir uma segunda instância sobre o mesmo projeto se já estiver aberto; usar a instância existente por ferramenta disponível ou cópia de trabalho isolada. Batchmode com log, verificar código de saída e resultados XML. Nunca concluir apenas com inspeção de código.

### Pontos de integração confirmados na main

Revisão conferida em 28/11/2026, commit `8c82ae2d257ed72f821bfeffeabf1c6b5f248505`. Os scripts de runtime abaixo ficam em `ScaryParty/Assets/Piaaria/Scripts/City/`.

| Local | Mudança a executar | Como verificar |
|---|---|---|
| `CityGenerator.GenerateBlocks`, sobrecarga com `placementResult` | Planejar sobre `CityData.blocks[i].polygon`, que já recebeu o inset. Inserir a seleção depois de `PizzeriaPlacementSolver.Solve` e do fallback `FindBestPizzariaBlock`, imediatamente antes de PASS 2. Se o fallback marcou `hasPizzaria` sem OBB confiável, excluir o quarteirão inteiro dos especiais. | Comparar índice, pose e acesso da pizzaria com a mesma seed e forçar um caso de fallback. |
| Loop de PASS 2 → `BlockFiller.FillBlock` | Por índice de bloco, copiar as reservas da pizzaria e acrescentar os OBBs do lote e da entrada. Preservar a lista original de `placementResult`. Com perfil desligado executar o caminho existente, inclusive o mesmo RNG e seedOverride. | Rodar modular, perímetro e grid. As três rotas já recebem `reservedOBBs`. Testar um lote aceito, um rejeitado e um perfil desativado em cada rota. |
| `GenerateLocally` → `DeliveryPointPlacer.PlaceDeliveryPoints` | Manter registro de prédios e endereços no fluxo atual. Colocar mobiliário após conhecer os pontos de entrega e antes de `BuildCityNavMesh()`. | Percorrer rota entre pizzaria e porta, regenerar a mesma seed e comparar IDs de entrega. |
| `IntersectionBuilder.PlaceTrafficLight` | Trocar a construção dos filhos visuais pelo prefab quando configurado. Preservar raiz lógica, grupo 0/1, arestas associadas, raio de parada e chamada única de `RegisterTrafficLight`. Preservar o papel visual `TrafficLightLens`. | Acompanhar ambos os grupos durante um ciclo com carro e travessia. Repetir sem prefab para conferir o visual legado. |
| `CityGenerator` e navegação | Preservar a inscrição de `HandleCityNavMeshReadyForSpawns` em `OnNavigationReady` e o protocolo de snapshot de ruas do cliente. | Entrar com cliente após fechamento de via e verificar o mesmo lote, tráfego e rota caminhável. |
| `Editor/Modular/ModularCityPreviewWindow.cs` | Integrar edição e diagnóstico no painel Odin existente, com acesso pelo Wizard geral. Entrada atual: Tools → Scary Party → Wizards → Cidade → Cidade Modular (Painel de Controle). Usar as abas Kit, Prédio, Cidade e Validação conforme a função. | Abrir pelos dois acessos e editar o mesmo perfil. Regenerar o preview e conferir que o asset de gameplay só muda ao salvar uma edição explícita. |

## 3. Fase 1 — pipeline de importação e catálogo

- Criar/importar modelos via editor, nunca alterar FBX originais. Para árvore 1: copiar `arvore1.blend1` para arquivo temporário `.blend`, abrir com Blender compatível, verificar meshes, texturas e dependências; exportar FBX com a mesma convenção dos outros assets. Manter backup original fora de Assets. Se falhar, registrar erro exato, não substituir silenciosamente por modelo inventado; deixar variante desabilitada e continuar restantes. Não instalar Blender sem autorização.
- Medir bounds de renderers em coordenadas locais do prefab (todos os filhos), footprint XZ, altura, base Y e eixos de frente. Registrar por modelo em relatório; verificar unidades FBX, transformação importada, escalas negativas, pivôs, materiais, normais, texturas, emissões, malhas múltiplas. Não aplicar escala arbitrária; ajustar wrapper visual para base em Y=0, frente canônica e escala coerente com jogador, portas, via e calçada. Guardar original intacto.
- Criar prefabs com root lógico de transformação identidade e filho visual, offsets editáveis; colliders em hierarquia separada e anchors semânticos. Árvores: cápsula ou box no tronco, considerar copa e altura livre, não bloquear copa inteira se personagem pode passar sob ela. Banco: boxes; âncoras de assento e aproximação opcionais. Gols: colisores nas traves, rede somente se necessário. Grades: boxes por segmento, abertura real preservada, sem box tapando furos transitáveis. Abrigo: boxes compostos sem fechar acesso; poste de sinais: cápsula/box; bicicletário: colisores simples. Não aplicar rigidbody ou NetworkObject em decoração estática.
- Integrar materiais ao preset visual vigente via VisualStyleManager/roles ou extensão compatível; preservar slots e acabamento cartoon, URP e iluminação noturna. Usar materiais compartilhados, MaterialPropertyBlock apenas se compatível com shader/performance, evitar `renderer.material` em massa. Semáforo: identificar luzes independentes, material slots e emissão; se uma única mesh/material, usar máscara ou separar visual não destrutivamente, sem alterar lógica.
- Criar `UrbanPropDefinition` (SO ou padrão existente), `UrbanPropCatalog`, `UrbanPropProfile`, `SpecialLotDefinition`, `CourtProfile`, `PlazaProfile`. Referências por ID estável, nunca por ordem do catálogo; categorias, prefabs/variantes ponderadas, limites de footprint, clearance, altura livre, escala/rotação, anchors, tags/superfícies, zones, peso, spacing, collision/nav mode, material roles, enabled flag. Validar pesos, dimensões, duplicidade, referências nulas. Perfil por CityConfig, opt-out para legado. Catálogo pode reutilizar classe equivalente encontrada.
- Importador idempotente: localizar assets por GUID/ID/caminho canônico, criar apenas faltantes, preservar alterações manuais e referências; opção explícita para reaplicar defaults. Undo no editor, dirty/save e relatório de ações. Sem AssetDatabase no runtime. Editor-only em pasta/assembly adequada.
- Criar um inventário de assets importados com bounds, pivô, materiais, colliders, orientação, flags e problemas. Testar segunda execução sem duplicatas.

## 4. Fase 2 — planejamento integrado de lotes especiais

### Fluxo alvo (refatoração mínima)

1. Grafo de ruas e polígonos existentes, geometria base, muralhas.
2. Resolver a implantação da pizzaria com solver existente; reservar OBBs, margens, entradas, spawn, estacionamento de motos e áreas de serviço. Não alterar posição por consumo extra do RNG de decoração.
3. Planejar praças/quadras nos polígonos válidos usando RNG próprio. Reservar footprint + margem + corredores de acesso (OBBs ou polígonos) antes de distribuir prédios. Permitir quarteirão inteiro ou misto. Se a geração atual combina solver e preenchimento em uma chamada, separar somente o necessário preservando fallback legado e ordem de randomização quando desabilitado.
4. Preencher espaço restante com `BlockFiller`/`ModularLotPlanner`; aplicar reservas tanto ao modo modular quanto aos legados ativos, sem construir por cima dos novos lotes.
5. Montar especiais e pizzaria; cruzamentos, marcações, travessias, semáforos existentes. Gerar entregas/portais e ancoragens necessárias; reservar áreas de aproximação. Quando uma reserva depende do ponto de entrega, realizar segunda passagem de validação, não bloquear acessos por ordem de execução.
6. Posicionar mobiliário nas áreas restantes; validar ocupação e conectividade. Inicializar pathfinder e NavMesh após toda geometria física estática. Se NavMesh for assíncrona, esperar sinal de prontidão antes de validações que dependam dela e ativação dos NPCs/spawns, preservando lifecycle existente.
7. Validar rotas, endereços, minimapa, spawns; iniciar população/trânsito/eventos. Emitir evento de geração conforme contrato existente, distinguindo `geometry ready` e `navigation ready` se necessário.

### Algoritmo

- `SpecialLotPlanner` produz dados puros (ID estável, tipo, blockId, footprint, rotação, perfil, seed local, entradas e corredores). `SpecialLotGenerator` consome layout; não toma decisões geométricas aleatórias fora do plano.
- Candidatos: bordas com acesso à calçada, retângulos orientados a borda, posições internas válidas com corredor externo; priorizar polígonos maiores e evitar cantos agudos. Conter retângulo completo e suas arestas no polígono (quarteirões podem ser côncavos); não apenas verificar vértices. Reutilizar OBB SAT e consultas de polígonos. Rejeitar conflitos com vias, muralhas, outras reservas e entradas. Limitar tentativas; fallback menor → outro candidato → pular com motivo.
- Primeiro atribuir mínimos viáveis, depois distribuir por peso e caps. Valores iniciais sugeridos: praça 12%, quadra 8% dos quarteirões elegíveis, mínimo alvo de 1 de cada se viável, cap global de 20% dos quarteirões (arredondamento documentado; em cidade pequena priorizar cap e não forçar mínimos), distância sugerida 40 m entre lotes do mesmo tipo, configurável. Contabilizar quarteirões únicos e, se útil, área ocupada; não tratar porcentagens como garantias.
- Preservar a meta mínima de destinos de entrega do CityConfig. Estimar capacidade de lotes residuais; se insuficiente, reduzir ou remover reservas especiais antes de instanciar; em fallback tardio, reconstruir de forma limitada e determinística ou desabilitar especial causador, sem loop infinito. Registrar motivo e contagens.
- Adicionar `SpecialLotLayout`/registros ao `CityData` com footprint e anchors para minimapa e navegação, sem referências serializadas a objetos runtime que causem vazamento. Manter `ZoneType` e semântica de zonas atuais; tipo de lote é campo independente.
- Criar roots identificáveis para especiais/props dentro da hierarquia gerada; Clear/Regenerate elimina filhos, listeners, caches, meshes runtime e registros. Respeitar edit mode, play mode e net despawn. Não duplicar terreno, colliders ou objetos após rebuild.

## 5. Fase 3 — montador procedural de quadras

### Presets de partida (ajustar por bounds reais e escala do jogo)

| Preset | Comprimento útil | Largura útil | Margem externa | Entradas alvo |
|---|---:|---:|---:|---:|
| Pequena | 18 m | 10 m | 1 m | 1 |
| Média | 24 m | 14 m | 1,5 m | 1 |
| Grande | 32 m | 18 m | 2 m | 2 |

- `CourtAssembler` monta raiz estável, piso nivelado com terreno, demarcações, gols opostos, segmentos de grade, aberturas e anchors. Separar layout lógico de instanciação. O comprimento/largura final pode ser quantizado para a largura real do módulo de grade, desde que footprint continue reservado; evitar deformação arbitrária dos modelos. Se for necessário segmento de fechamento, usar peça compatível ou solução parametrizada com visual validado; sem buracos acidentais, sobreposição ou postes duplicados.
- Gols centralizados nas extremidades curtas, voltados para dentro; usar anchor/offset canônico após inspeção. Reservar profundidade, evitar clipping com grades. Piso esportivo com material compartilhado, linhas via mesh simples ou shader/material do projeto, sem z-fighting. Não criar outro solo se mesh existente puder receber acabamento compatível; não sobrepor colliders coplanares.
- Grades normais e furadas: pesos configuráveis; inspecionar função real das variantes antes de utilizar. Se nenhum modelo tiver entrada compatível, reservar lacuna explícita na sequência de módulos. Abertura acessível alinhada à calçada, largura baseada no maior agente elegível (inclui margem). Entradas não podem coincidir com gol ou esquina; pelo menos uma saída válida. Não criar portão animado obrigatório nem prometer física de rede.
- Criar anchors `Entrance`, `Approach`, `Center`, `GoalA`, `GoalB`, opcionais para eventos futuros. Colisores simples, NavMesh navegável dentro e fora; testar conexão do corredor até centro e saída. Motos colidem com grades; não alterar lógica de carro. Sem bola, partida de futebol, NPC esportivo ou mecânicas extras nesta fase.
- Validar 4 lados, junções e cantos; cobertura de perímetro excluindo aberturas autorizadas, posição dos 2 gols, bounds do lote, largura da entrada e caminhos. Testes com diferentes rotações e dimensões.

## 6. Fase 4 — montador procedural de praças

- `PlazaAssembler` consome layout estável: praça linear, central, em cruz e de esquina; selecionar layouts compatíveis com formato, entradas e área. Para irregular, ocupar somente região válida; não estender terreno para rua. Pode usar módulos retangulares ou malhas de canteiro simples. Cores/materiais do visual preset.
- Criar rede de caminhos de entrada até interior; preferir dois acessos conectados a calçadas distintas, quando possível. Definir largura a partir dos agentes e regras de gameplay (sugestão inicial de 1,5–2 m livres, validar). Canteiros fora de caminhos, sem degraus impeditivos. Ajustar Y conforme terreno/sidewalk. Banco voltado a caminho ou área de convivência, com área de aproximação livre; evitar troncos, bordas e acesso. Meta inicial 2–6 bancos conforme área e dimensões reais, não forçar.
- Distribuir árvores por amostragem determinística de candidatos em canteiros, com pesos das 3 variantes, raio de copa, footprint do tronco, altura livre e afastamento de entradas/edificações. Rotação Y e escala moderada (0,9–1,1 sugerido) após validar proporções. Não colocar árvore em via/calçada de passagem; evitar copas invadindo prédio ou câmera crítica. Se primeira árvore indisponível, usar variantes válidas explicitamente com aviso. Proteger corredor navegável, não usar collider gigante para copa.
- Anchors de acesso, centro, passeio e assentos para futuros usos. Sem NPC sentando nesta entrega. Gerar dados de footprint e caminhos para minimapa e validação. Testar travessia entre acessos e aproximação dos bancos.

## 7. Fase 5 — mobiliário urbano e semáforos

### Solver comum

`UrbanOccupancyMap` registra footprints, clearance e regiões proibidas de prédios, portas, pizzaria, entregas, spawn, faixas, cruzamentos, vias, muralhas, lotes e mobiliário. Pode usar grid/hash espacial com consulta broadphase + OBB/polígono narrowphase. Usar geometria efetiva de `StreetGraph`/calçadas e pontos de cruzamento; candidatos derivados do segmento por distância acumulada, tangente e normal lateral. Nunca posicionar por Raycast aleatório de cena ou ordem de resultados de física como fonte do determinismo. Raycast pode ser usado para validação/altura se resultados estáveis; preferir altura da superfície conhecida. Proteger faixa contínua de caminhada conforme raio/agentes, não apenas vértices isolados. Ordenar IDs/segmentos/lados/candidatos, limitar tentativas, registrar rejeições por motivo. Sem sobreposição, sem objetos suspensos ou enterrados.

### Regras por componente

| Componente | Regra inicial configurável | Integração |
|---|---|---|
| Ponto de ônibus | Preferir avenidas; 40–80 m de espaçamento sugerido por lado; perto de espaços públicos; afastado de esquina, faixa, porta e parada de veículo. Frente voltada à via e compatível com lado da circulação. | Se calçada estreita, usar recuo em lote/reserva válido e conectado; se não existir, pular. Não encolher artificialmente nem criar ônibus. |
| Bicicletário | Priorizar praças/quadras, depois comércio e pizzaria se houver espaço fora de spawn/área de moto. Evitar esquinas. Distância mínima configurável, início 12 m. | Posicionar em faixa de mobiliário, manter acesso e área de aproximação. Sem bicicletas inventadas. |
| Placa de rua | Cruzamentos, uma por posição lógica/canto apropriado, fora de faixa e giro; evitar duplicação. | Orientar para leitura de pedestres/condutores; nome estável por rua lógica. |
| Placa de trânsito | Candidatos em aproximações/avenidas, distância de cruzamento coerente e configurável; evitar colisão com placa de rua ou semáforo. | Apenas sinalizações compatíveis com modelo e regras existentes; não criar indicação de PARE/limite enganosa. |
| Semáforo | Posições e braços/approaches já definidos pelo sistema de cruzamento. | Substituir visual no fluxo existente, não criar segundo controlador nem semáforo decorativo solto. |

### Semáforo funcional

Inspecionar `IntersectionBuilder`, `TrafficLight`, `IntersectionTrafficController`, `PedestrianCrossing`, `TrafficManager` e ciclo de estados. Criar adaptador visual ou prefab configurado com os componentes existentes, mantendo API, registro e associação ao sentido/lane. Mapear vermelho/amarelo/verde para renderers ou emissões, atualizar por evento/estado, inicializar corretamente, remover representação antiga sem perder lógica. Conferir sincronização existente, inclusive late join e alterações de estado; se estado depender de tempo local, preservar/ajustar autoridade de acordo com contrato de rede existente, nunca criar relógio paralelo. Fallback visual antigo se novo prefab inválido, com warning explícito. Testar transições, veículos parando/andando e pedestres atravessando. Não adicionar luz real por semáforo indiscriminadamente.

### Nomes de rua e sinalização

`StreetNameRegistry` (ou sistema equivalente) agrupa segmentos de uma mesma via lógica por metadados existentes; se ausentes, usar continuidade geométrica/topológica estável e classes de via, com regra explícita em bifurcações. IDs e nomes determinísticos, sem `string.GetHashCode`; catálogo de nomes editável, resolução de duplicidade. Texto 3D/TextMeshPro somente se superfície do FBX permitir, com fallback visual e sem alterar endereços existentes. Exibir nomes no minimapa como opção posterior à integração principal; não migrar IDs de entrega. Para placas de trânsito, verificar forma/material e usar apenas variantes suportadas pelo asset; se placa genérica, manter decorativa neutra. Nenhuma regra de tráfego nova nesta fase.

## 8. Fase 6 — determinismo, gameplay e integração

- Separar streams de RNG de novos sistemas com hash estável explícito (ex.: FNV-1a sobre inteiros e bytes estáveis ou método já testado), ID fixo de subsistema, seed principal, blockId, lotId, side e slot. `System.Random` existente pode ser reaproveitado quando compatível; não usar UnityEngine.Random global, GUID novos em runtime, relógio, enum ordinal mutável, Dictionary/HashSet sem ordenação ou `GetHashCode` instável. Seed 0 mantém contrato atual de escolha pelo host. Não modificar consumo do RNG legado quando feature desligada.
- Mesmo seed e config/catalog com mesma versão devem gerar manifesto ordenado contendo grafo, pizzaria, lotes, perfis, IDs, transforms quantizados, variantes, entregas e props; hash de bytes canônico, sem referências Unity. Detectar versões divergentes de catálogo/config, registrar/impedir geração incompatível via mecanismo de handshake existente ou extensão mínima. Não assumir que seed sozinha resolve divergência de dados entre builds. Mudança de conteúdo em lote pode mudar prédios/entregas por ocupação legítima; adicionar variante puramente visual não deve fazê-lo. Separar RNG de conteúdo do RNG de footprint; se variante tiver footprint distinto, usar envelope compatível ou revalidar ocupação.
- Estáticos gerados localmente sem NetworkObject; objetos dinâmicos autoritativos pelo servidor conforme Netcode existente. Late join, reconnect, clear e regenerate não duplicam objetos, listeners nem estado. Não quebrar snapshots de bloqueios de ruas/closure revision do `CityGenerator`.
- NavMesh: incluir pisos navegáveis, obstáculos simplificados, layers/areas corretas; seguir configuração de agentes existentes (players, NPCs, monstros); preservar links e portais de prédios. Validar por `CalculatePath` ou API equivalente e grafo; se lote/prop inválido, remover elemento responsável ou rejeitar candidato antes da ativação, com rebuild limitado se necessário. Não desativar colliders para esconder problemas. Rotas de carros só em faixas atuais, motos não atravessam grades. Manter muralhas e testes existentes.
- Entregas: validar acesso à pizzaria e todos os pontos selecionados, preservar ID e registry; mínimo configurado. Spawns e teleporte apenas quando navegação pronta conforme contrato atual. Pontos especiais não são automaticamente endereços de entrega.
- Minimap: consumir footprints/IDs de `CityData`, distinguir praça (verde) e quadra (tom esportivo/ícone), respeitar escala, zoom/pan, rota e preset atual; usar pipeline existente, sem câmera extra. Se minimapa usa renderização direta, adicionar camada/semântica compatível. Rótulos opcionais, legíveis e sem poluição.
- VisualStyle/iluminação: registrar novos materiais/categorias, validar sombras diurnas/noturnas, evitar PointLights em excesso. Preservar visual cartoon atual, efeitos de janela/iluminação existentes.
- Trailer Studio: usar mesmo `CityGenerator` offline e profile, habilitar opção explícita de conteúdo urbano no preset; revisar enquadramentos/spawns de takes e colisões sem refazer studio. Não disparar gravações pesadas sem necessidade para validar integração; teste rápido de geração offline e take representativo se viável.

## 9. Fase 7 — Wizard geral / Odin

Localizar o Wizard geral efetivamente mergeado e o `ModularCityPreviewWindow`; estender área Cidade, sem criar janela duplicada se houver arquitetura compartilhada. Manter atalhos antigos apontando para seção correta se compatível. Usar Odin (grupos/abas, `ValueDropdown`, `InfoBox`, `InlineEditor`, `PreviewField`, validação, botões com condições, `Tooltip`/`InfoBox`), respeitar padrões existentes.

Abas: Visão geral; Configurações; Lotes (Quadras/Praças); Catálogo urbano; Distribuição; Preview; Auditoria. Selecionar SO por tipo/categoria e busca, sem navegar em pastas manualmente. CRUD para definições/perfis/variantes com ID persistente, duplicação com novo ID, exclusão confirmada e análise de dependências; desabilitar exclusão de asset referenciado ou permitir desativação não destrutiva. Undo/Redo, salvar, validação inline, mudança de asset registrada, preview separado do runtime.

Viewport real com `PreviewRenderUtility` ou infraestrutura existente: orbit/pan/zoom, enquadrar objeto, reset, vista superior/frontal, iluminação, grade, toggles de colliders/bounds/anchors/footprints/clearance/caminhos, legenda de candidatos rejeitados. Preview de modelo individual, quadra/praça completa, quarteirão misto e cidade por seed. Reusar meshes/prefabs do runtime, não desenhar maquete fake. Preview não deve instanciar persistentes, alterar assets, consumir seed do gameplay ou vazar objetos; limpar recursos ao fechar/reload. Botões gerar nova seed, regenerar mesma seed (verificar se método existente altera seed; corrigir sem quebrar geração normal), limpar, importar/revalidar, executar auditoria, exportar relatório. Parametrização com unidades, defaults, intervalos e tooltips explicando efeitos. Não editar valores de runtime em asset sem ação explícita; evitar rebuild por tecla, debounce ou botão de aplicar.

## 10. Fase 8 — performance, testes e entrega

### Performance

- Compartilhar meshes/materiais; usar batching/instancing/SRP Batcher conforme URP e shaders reais; medir, não habilitar técnicas incompatíveis automaticamente. LOD para árvores somente se necessário e sem pop excessivo; reduzir sombras de objetos pequenos quando indicado. Agrupar grades estáticas se preservar colisores, IDs e culling; não combinar cidade inteira em uma mesh gigante. Evitar `Update()` por prop, `FindObjectsOfType` em loops, alocações e consultas O(n²); indexar ocupação, limitar retries, fazer build de NavMesh apenas quando necessário. Limpar meshes/materials criados no runtime sem destruir assets compartilhados.
- Comparar baseline e versão nova com mesma seed, tamanho, resolução, hardware, preset, número de jogadores e duração. Registrar geração total, nav build, CPU/GPU frame time (mediana e p95 quando possível), draw calls/batches, triângulos, memória, GC e contagem de objetos. Medir em build quando possível, não só editor. Não inventar FPS; se regressão material, reduzir densidade/overhead e reportar trade-off. Sugestão de alerta: >10% de aumento p95 frame time ou >20% de tempo de geração na configuração alvo, investigar em vez de afirmar falha universal. Configurar perfil de baixa densidade.

### Matriz de testes (automatizar com Unity Test Framework e infraestrutura existente)

| Grupo | Teste / critério |
|---|---|
| Import | 13 fontes verificadas; 12 FBX importados, árvore 1 recuperada ou limitação explicitada; bounds finitos, pivôs, materiais, colliders e anchors válidos; importador reexecutado sem duplicação. |
| Geometria | Polígonos convexos/côncavos, bordas diagonais, lotes estreitos, cap e fallback; footprint e clearance dentro do lote; nenhum overlap com via/pizzaria/muralha/prédio. |
| Quadras | Dois gols corretos; grades contínuas exceto entradas, nenhum clipping; entradas alinhadas e acessíveis; teste de todas as variantes, rotações e presets. |
| Praças | Caminhos conectados, bancos acessíveis, árvores sem bloqueio; quatro layouts; fallback e zero variantes inválidas. |
| Props | Ambos os lados da via; curtas/longas, cruzamentos, faixas, calçadas estreitas; recuos válidos ou skip; espaçamento; sem invasão da via/portas. |
| Semáforo | Estados visuais e lógicos concordam, carros/pedestres funcionam, fallback, late join; sem controlador duplicado. |
| Determinismo | Mesma seed/config, ordem de catálogo embaralhada sem alterar ID/pesos, geração repetida e limpeza; compare manifestos; variante visual compatível não altera estrutura. |
| Regressão | Feature off reproduz baseline lógico e resultados dos testes existentes; pizzaria, entrega mínima, muralhas, carro, moto, monstros, loading, cenas e trailer. |
| NavMesh | Acessos à pizzaria/entregas, praça atravessável, quadra alcançável; nenhum agente ativo antes do ready; verificar rota do grafo e caminhos físicos. |
| Multiplayer | Host + pelo menos 1 cliente, idealmente 4 conforme capacidade; seed, manifesto, transforms, estados de semáforo, closures e late join; clear/reconnect sem duplicação. |
| Wizard | Criar/editar/duplicar/excluir com dependências, undo, dropdown, tooltip, preview, regenerar mesma seed, limpar, persistência e reload. |
| Performance | Comparação baseline e feature on, perfil de baixa densidade e build real quando possível. |

### Bateria de seeds

Executar no mínimo 100 seeds distintas em testes de planejamento/determinismo, distribuídas pelos perfis de tamanho disponíveis. Sugestão 1–100 mais fixtures degeneradas e seeds de regressão conhecidas. Para cada seed, salvar contagens, rejeições, hash e erros. Executar amostra representativa de geração completa + NavMesh em Unity (pelo menos 10 seeds, incluindo pequena/média/grande e piores casos); aumentar para 100 gerações completas se custo e ambiente permitirem. Distinguir claramente testes puros de geração completa e testes multiplayer. Não afirmar que todas as 100 passaram em runtime se apenas planejamento foi executado. Erros devem registrar seed e perfil reproduzíveis. Repetir seeds falhas depois das correções. Não desabilitar testes para passar.

### Comandos e execução real

Usar versão do Editor do projeto, caminho real no Windows/ambiente atual e runner existente quando disponível. Exemplo adaptável em PowerShell (não executar sobre projeto aberto):

```powershell
& $UnityExe -batchmode -nographics -projectPath $ProjectPath -runTests -testPlatform EditMode -testResults "$ReportDir/editmode.xml" -logFile "$ReportDir/editmode.log"
& $UnityExe -batchmode -nographics -projectPath $ProjectPath -runTests -testPlatform PlayMode -testResults "$ReportDir/playmode.xml" -logFile "$ReportDir/playmode.log"
```

Verificar suporte da versão, resultados XML, exit code e logs; testes que precisem de gráficos devem executar sem `-nographics` em ambiente gráfico apropriado. Não usar `-quit` indiscriminadamente com test runner assíncrono. Usar batch entrypoints existentes (`ModularCityBatchRunner`, se aplicável) ou adicionar runner de auditoria editor-only. Não modificar configurações globais nem abrir portas de rede desnecessárias. Fazer smoke test no PlayMode da cena real e build alvo existente quando possível. Se editor indisponível, fornecer comandos reproduzíveis e status NÃO EXECUTADO, não inventar log.

## 11. Estrutura proposta e responsabilidades

Alterar somente os arquivos necessários: `CityGenerator`, `CityConfig`, `CityData`, `BlockFiller`, `ModularLotPlanner` se necessário, `IntersectionBuilder`/visual de `TrafficLight`, integração NavMesh/minimapa/trailer/visual e Wizard. Novos nomes indicativos (reusar equivalentes):

```text
City/SpecialLots/
  SpecialLotDefinition.cs / SpecialLotLayout.cs
  SpecialLotPlanner.cs / SpecialLotGenerator.cs
  CourtProfile.cs / CourtAssembler.cs
  PlazaProfile.cs / PlazaAssembler.cs
City/UrbanProps/
  UrbanPropDefinition.cs / UrbanPropCatalog.cs / UrbanPropProfile.cs
  UrbanOccupancyMap.cs / UrbanPropPlacementSolver.cs / UrbanPropGenerator.cs
  StreetNameRegistry.cs / TrafficLightVisualAdapter.cs (somente se necessário)
City/Editor/
  UrbanAssetImporter.cs / UrbanAssetValidator.cs
  Tests/SpecialLotTests.cs / CourtAssemblyTests.cs / PlazaAssemblyTests.cs
  Tests/UrbanPlacementTests.cs / CityDeterminismTests.cs
```

Separar runtime e editor. Preferir composição e contratos pequenos, não uma classe monolítica. Não adicionar dependência externa desnecessária. Preservar compatibilidade de serialização (FormerlySerializedAs se renomear campo existente), cenas e GUID. Documentar interfaces, pontos de entrada e parâmetros.

## 12. Commits, prioridades e checkpoints

| Ordem | Commit sugerido | Gate |
|---|---|---|
| 1 | `feat(city): import urban assets and deterministic catalogs` | Importação e validação, baseline registrado, compile. |
| 2 | `feat(city): reserve procedural special lots` | Reservas/footprints, regressão feature off, compile. |
| 3 | `feat(city): assemble modular sports courts` | Quadras completas, acessíveis, testes. |
| 4 | `feat(city): generate public plazas` | Praças e caminhos, testes. |
| 5 | `feat(city): place street props and integrate traffic lights` | Props sem colisão, semáforo funcional. |
| 6 | `feat(city): integrate urban navigation and multiplayer` | Minimap, visual, gameplay, hashes, trailer e rede. |
| 7 | `feat(editor): extend city studio urban workflows` | CRUD e preview funcional com Odin. |
| 8 | `test(city): validate seeds and urban performance` | Correções, testes e relatório. |

Cada fase deve compilar quando Editor disponível; não afirmar compile sem teste. Cada commit autocontido. Se ocorrer blocker, isolar, registrar e continuar tarefas independentes. P0: importação, reservas, montagem, semáforo, navegação, multiplayer, regressão e teste básico. P1: Wizard robusto, minimapa, auditoria extensa e otimização. P2: refinamentos de nome de rua, variantes decorativas adicionais, LODs quando necessários. P2 não deve atrasar P0/P1; se não concluir, relatar claramente. Escopo exclui ônibus circulando, futebol jogável, sentar NPC, novos eventos, bicicletas jogáveis e alteração de narrativa/endereços de entrega.

## 13. Relatório final exigido

Criar `RELATORIO_EXPANSAO_CIDADE.md` na área de documentação do repositório (ou padrão existente), com: HEAD inicial/final e commits; arquivos criados/modificados; classes reaproveitadas; inventário de assets, bounds e materiais; CityConfigs realmente atualizados; parâmetros efetivos; capturas reais quando disponíveis; relatório das seeds (quantidade de testes puros/completos, falhas, razões de skip); regressão, rede/late join, NavMesh, tráfego e performance; instruções para usar City Studio (menu real, gerar, mesma seed, limpar, auditar, CRUD, preview); instruções de execução manual/CI; erros conhecidos e blockers, testes NÃO EXECUTADOS e próximos passos. Incluir links relativos a logs/resultados quando disponíveis, sem dados sensíveis. Nunca fabricar screenshots, resultados, FPS ou commits.

## 14. Instruções de uso esperadas após implementação

Abrir cena real de gameplay ou cena de teste existente, selecionar CityConfig efetivo e habilitar conteúdo urbano; abrir Wizard geral → Cidade; conferir catálogo e validar; escolher perfis, seed e densidade; gerar preview e cidade; testar travessia, entrega, carros, semáforos, moto e monstros; regenerar mesma seed e comparar manifesto; testar host/cliente; executar auditoria e consultar relatório. O Antigravity deve atualizar estas instruções com nomes reais de menus/botões após implementar, sem obrigar usuário a configurar manualmente todos os prefabs.
