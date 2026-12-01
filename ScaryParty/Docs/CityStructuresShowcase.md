# Estruturas configuráveis e showcase por seed

Implementação na branch `feat/city-presets-showcase`. A validação feita nesta entrega é estática; importação/compilação pelo Unity, NUnit, renderização, física, Recorder e Host + Client ainda exigem teste no Editor. Não foram executados Unity, batchmode ou builds.

## Começar no Builder

1. Abra **Tools > Scary Party > Wizards > Cidade > Cidade Modular (Painel de Controle)**, selecione o CityConfig e o catálogo das 12 peças já usados pelo projeto.
2. Na aba **Estruturas**, use **Criar/abrir catálogo inicial** e **Vincular catálogo ao CityConfig selecionado**. Também existe **Setup e Uso Único > Cidade Modular > Criar Catálogo de Estruturas**.
3. O utilitário cria definições, materiais base e um prefab de física registrado em `DefaultNetworkPrefabs`, por APIs do Editor. Ele preserva assets existentes. Versione os assets e seus `.meta` depois de configurar.
4. Todos os presets e regras novos começam com **generate desligado**. Ative apenas o conteúdo escolhido. Para ensaiar com caixas, marque **allowPlaceholders**. Para a entrega final, desmarque essa opção: peças obrigatórias devem ter modelo, **Ready** e **available**; dependência opcional ausente é omitida.
5. Os prédios novos substituem parcelas do gerador **Modular**, respeitando zona, probabilidade, peso, limite e dimensões. Sem catálogo, ou sem candidato elegível, permanece o prédio padrão. O modo legado de prédios continua sem essa substituição.

O catálogo fica em `Assets/Piaaria/CityPresets`. Nomes curtos são usados nos prefabs e materiais. O utilitário não instala conteúdo novo automaticamente em cenas/configurações existentes.

## Conteúdo inicial

| Preset | Composição inicial para substituir por arte |
|---|---|
| Obra | Base modular, identidade da obra, operário visual e cone opcional |
| Padaria | Base modular, fachada e mesas no recuo do lote |
| Cinema | Base modular, fachada e bilheteria |
| Hotel | Base modular, fachada e entrada de serviço |
| Floricultura | Base modular, fachada e vaso opcional |
| Mercadinho | Base modular, fachada e caixote opcional |
| Oficina | Base modular, fachada e pneus opcionais |
| Estacionamento | Piso e divisórias de vagas, sem endereço de entrega |
| Parquinho | Composição independente de exemplo, sem endereço de entrega |

Regras de mobiliário: poste com conexão por anchors, carrinho, cone, caixa, pneus, relógio de praça, antena no telhado, vaso e caixote. Quadras, praças e os props do catálogo urbano anterior continuam no pipeline existente. O novo exemplo de parquinho não substitui automaticamente o modelo pronto anterior. Cebola e utensílios de cozinha estão fora do escopo.

## Trocar modelos e materiais

Abra a peça na composição ou em **Editar peça compartilhada**. Arraste um prefab/FBX estático em `source`; escolha os caminhos das meshes (lista vazia significa todas). Use **Remapear slots após trocar o modelo** se os materiais/caminhos mudaram. Ajuste rotação, **Encaixar** proporcional ou largura/altura/profundidade, e offset. O pivô visual é centralizado em X/Z e apoiado em Y=0, sem modificar o FBX.

A prévia permite orbitar/zoom, ver o lote, volumes de referência, pessoa de 1,80 m, caixas/cápsulas de colisão e anchors. Os ajustes ficam em rascunho. **Salvar peça e reconstruir prefab** preserva o GUID do prefab e verifica os presets que compartilham essa peça. **Salvar preset** persiste sua composição; salve ou descarte primeiro alterações da peça aberta. O catálogo e suas regras são campos diretos, com Undo; os rascunhos de peça/preset não são autosalvos ao fechar a janela.

Para materiais, **Criar cópias base editáveis** mantém o material original intacto. Edite as cópias e use **Converter materiais pelo preset ativo**. A ferramenta utiliza o pipeline visual atual, grava referências concretas por caminho de renderer/slot e reutiliza seus resultados. Se o perfil/regras mudou, atualiza a biblioteca alcançável antes de marcar os hashes globais como atuais. Salvar repetidamente reutiliza o mesmo caminho curto.

`referenceSize`, colisores e anchors são o contrato lógico. Escala/rotação/offset da arte não alteram esses campos. Para mudar a ocupação, altere explicitamente o lote/footprint e seus colisores. Arte que ultrapassa o lote ou footprint é rejeitada; o gerador registra o motivo e mantém a alternativa padrão. Antenas em presets usam `roofAnchor`, independente dos bounds do modelo.

Os modos **Kit12**, **Hybrid**, **Composition** e **CompleteModel** usam o mesmo assembler. CompleteModel representa o modelo completo como uma peça na composição. Os prefabs exportados são artefatos reutilizáveis; a geração recompõe a definição com o mesmo assembler para não depender de um cache desatualizado.

```mermaid
flowchart TD
    A[CityConfig e seed] --> B[Parcelas do gerador modular]
    C[Catálogo de estruturas] --> D{Elegível e cabe?}
    B --> D
    D -->|Sim| E[Assembler compartilhado]
    D -->|Não| F[Prédio padrão]
    G[Builder e ajustes de arte] --> E
    E --> H[Geometria e contrato lógico]
    H --> I[Gameplay ou showcase]
```

## Física e rede

Carrinho, cone e caixa têm opção Dynamic. Até 32 instâncias, ordenadas por ID, são simuladas; excedentes continuam estáticos e entram no bake de navegação. Objetos móveis não entram como obstáculos estáticos no bake. O Host simula Rigidbody; clientes usam corpos cinemáticos e recebem movimento de um `CityDynamicPropNetwork` registrado, com `NetworkObject`, `NetworkTransform` e identificação/seed/assinatura em NetworkVariables. Os proxies usam Spawn/Despawn no servidor, inclusive ao regenerar a cidade; o estado de spawn atende late-joiners.

O criador do catálogo registra `Prefabs/physics.prefab` em `DefaultNetworkPrefabs`. Se sua sessão utiliza outra lista, inclua esse prefab nela **antes de iniciar a sessão**, em ambas as cópias do projeto. Sem registro, a física nova permanece estática. Não há impulso autoritativo solicitado pelo cliente: a colisão precisa existir na simulação do Host. Um objeto que cai 20 m abaixo da posição inicial é reposicionado. O comportamento em latência, tráfego e colisão com players remotos precisa ser validado em Host + Client.

## Showcase e gravação

No Inspector do CityGenerator, clique **Criar cena dedicada de Showcase por seed**. A ferramenta pede para salvar mudanças pendentes na cena e abre uma cena própria. Salve-a com outro nome. A primeira seed é copiada da cidade atual, quando disponível.

Entre em Play Mode, selecione o objeto **City Generation Showcase**, use **Preparar cidade** e depois **Reproduzir**. A geração real ocorre com câmera desabilitada e renderers ocultos; o controlador aguarda NavMesh e um frame completo antes de liberar a reprodução. Um clone temporário do CityConfig desativa trânsito e pedestres, e o showcase não inicia sistemas de gameplay. O modo funciona no Editor e recusa uma sessão de rede ativa.

| Etapa | Exibição |
|---|---|
| 1 | Contornos dos quarteirões |
| 2 | Ruas, cruzamentos e grafo de ruas |
| 3 | Calçadas, faixas e marcações |
| 4 | Pizzaria |
| 5 | Construções e lotes em grupos |
| 6 | Mobiliário urbano |
| 7 | Indicadores dos pontos de entrega |
| 8 | Cidade completa, iluminação e órbita final |

Asfalto e calçada são submeshes de uma única geometria no gerador. O showcase cria renderers de apresentação separados e mantém a colisão original. A revelação é por visibilidade em lotes, sem deformar meshes ou usar dissolução de shader. Os guias mostram o grafo e destinos; não representam uma rota de entrega calculada.

**Pausar**, **Próxima etapa**, **Reiniciar**, **Mostrar cidade completa**, **Próxima seed** e **Cancelar** controlam a apresentação. Reiniciar reutiliza a cidade já preparada; trocar seed gera novamente. Seed zero é resolvida em um valor explícito antes do take. Câmera enquadra os bounds da cidade; Cancelar limpa a cidade temporária, guias e recursos gerados e restaura configuração/câmera.

Com Unity Recorder instalado, **Gravar lista de seeds** cria um clipe por seed em uma pasta fora de `Assets`, a 1920×1080/30 fps. A ponte usa reflexão para não adicionar dependência obrigatória. Preparação, bake e frames de aquecimento ficam fora do take. Cada vídeo recebe um JSON com seed, configuração, assinatura e duração. Nomes incluem índice/seed/sufixo e não sobrescrevem takes anteriores. Ausência/incompatibilidade do Recorder produz mensagem; a reprodução permanece disponível. A compatibilidade dessa ponte deve ser conferida com a versão instalada no Editor.

## Validação e limites desta entrega

Validação automática executada: análise sintática C# por tree-sitter, `git diff --check`, revisão de símbolos/APIs locais e integridade dos novos `.meta`. Isso **não é compilação Unity**. `CityStructureTests` foi escrito, mas **não foi executado**.

Checklist manual, antes de merge:

1. Deixar Unity importar, confirmar Console sem erros e executar `CityStructureTests` no Test Runner do Editor.
2. Gerar uma seed sem catálogo e com todos os novos itens desativados; comparar ruas, lotes/pizzaria/endereço do conteúdo preexistente.
3. Criar o catálogo duas vezes e confirmar que ajustes e GUIDs se mantêm. Ativar um preset/prop, permitir placeholders e regenerar. Desativá-lo deve remover somente seu conteúdo novo, sem uma reserva vazia dedicada.
4. Trocar uma peça por FBX deslocado e girado; encaixar, salvar, reabrir e confirmar mesmo tamanho/pivô. Verificar materiais multicor, remapeamento após trocar FBX, repetição de conversão sem duplicatas e Undo.
5. Exercitar uma peça compartilhada em dois presets; tentar salvar arte/colisor fora do lote. Conferir acesso à entrada, calçada transitável, antena e fios sem atravessar prédios.
6. Host + Client com o mesmo catálogo/NetworkPrefabs: empurrar os props, entrar depois, trocar seed, desconectar e repetir. Comparar o manifesto e confirmar ausência de objetos/proxies órfãos.
7. Showcase nas seeds 12345, 67890 e 24680: preparar, reproduzir, pausar, reiniciar, próximo estágio, cancelar no preparo e no take; repetir uma seed e conferir geometria idêntica. Conferir memória após ciclos e nenhum NPC/trânsito/jogador ativo.
8. Recorder: gravar duas seeds, conferir um vídeo/JSON por seed, início sem loading, final completo, rótulos/câmera corretos e cancelamento sem deixar gravação ativa.

Limites de conteúdo: os novos assets iniciais são placeholders, não modelos finalizados. A importação de peças copia meshes estáticas e materiais, não scripts de gameplay, Animator ou rig/skinned mesh. O operário é um slot visual de composição; não adiciona uma nova IA/interação de cliente. A ferramenta não cria colisão detalhada automaticamente a partir do FBX: edite o contrato simples de caixas/cápsulas. O preset de estacionamento reserva a parcela e desenha vagas; não adiciona uma simulação de estacionamento de carros.
