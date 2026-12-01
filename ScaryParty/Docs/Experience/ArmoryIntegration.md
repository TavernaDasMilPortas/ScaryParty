# Armory / combate — integração e validação

Branch fix/armory-combat-integration. Base main 04cd1c53. O instalador importa os 7 FBX gerados pelo pacote local; o repositório não contém os novos binários do Blender nesta etapa.

## Importação
1. Fechar Play Mode. Exportar os sete .blend com o pacote de exportação local, usando a raiz Unity que contém Assets e ProjectSettings.
2. Abrir Tools > Scary Party > Armas > Armory Studio. Clicar Instalar / atualizar animações. Conferir todos os 7 assets. O instalador gera prefabs, perfis, materiais e clipes e atualiza os dois CharacterAnimator.
3. Ajustar o modelo Armory e seus Slot_1/2/3/4 no prefab. Ajustar GripPoint/MuzzleAnchor nos prefabs Visual_*; poses de rack em stationSlotPose dos perfis.
4. No Armory Studio abrir Encaixe / rig para cada arma e Pizza. Ajustar FP e remotos usando o Attachment Studio original, salvar. Repetir para as duas mãos da pizza. Os perfis com a chave Pizza são sincronizados pelo Studio original.
5. Commit dos FBX, .meta, prefabs, materiais, clips, máscaras, perfis e controllers gerados; todos os peers devem executar a mesma versão de código e assets (DTO de arma mudou).

## Decisões
- Quatro slots: duas pistolas individuais, espingarda, porrete. E devolve a arma ao slot correspondente; slots não somem com visual.
- Porrete: uma mão direita, sem munição, ataque de curto alcance, proibido pilotando. Ajustar parâmetros em WeaponRules.
- Mouse semiautomático: clique durante a janela de .18 s do cooldown pode ser enfileirado. Não há fogo contínuo por segurar.
- Recarga dura 1.4/2s no servidor. Cancelada por troca, bandoleira, morte, montagem incompatível, pedido de cancelamento ao abrir menu. Reserva reabastecida no rack quando recarga termina.
- F8 (Editor/development) mostra estado, resultado e motivos de rejeição.
- Dano: flash local .32 s e deslocamento de até .35 m aplicado ao CharacterController do dono, com colisão. Não desloca motorista/nocauteado. Reação usa o fluxo owner-authoritative de movimento já existente.
- A máscara exclui pernas e quadril. Pose inicial e ataque são derivados dos clips do artista; não substitui animações de locomotion.
- Materiais usam shader Illustrate Opaque e cor do modelo, sem substituir materiais calibrados existentes; ajuste fino no preset ativo continua necessário.
- Sem clip exclusivo de recarga, mira, equipar/desequipar; mira usa pose derivada, recarga usa Game Feel.
- Sem SFX exclusivo de porrete: evita disparo de arma de fogo, usa feedback de impacto existente.

## Validação obrigatória
1. Host sozinho: 12 tiros pistola, 6 espingarda, duas recargas completas, reabastecer perto do rack, repetir.
2. Host + cliente: duas pistolas simultâneas, concorrência pelo mesmo slot, tirar/devolver armas individuais, visualizar remoção em todos os peers, late join.
3. Guardar espingarda G, pegar pistola e verificar bandoleira, devolver pistola, sacar espingarda. Moto: pistola funciona; espingarda/porrete bloqueados.
4. Abrir/fechar menus durante clique e recarga; testar perda de foco, morte, reset de noite, desconexão.
5. Verificar se ambos veem animações, dano em monstros, áudio, crosshair, recuo. Validar visual do porrete e pizza, clips e máscara em todos os personagens.
6. Dano em host/cliente: flash apenas na vítima, deslocamento com parede, nocaute/moto; outros clientes observam movimento.
7. EditMode WeaponRegressionTests. Não há execução de Unity neste ambiente; revisão estática não equivale a teste Play Mode.

## Encaixes nas costas — 01/12/2026
1. Fora do Play Mode, abra Armory Studio > **Nas costas** na linha Shotgun, ou Tools > Scary Party > Armas > **Ajustar escopeta nas costas**. É necessário instalar os modelos primeiro.
2. O Attachment Studio abre em **Costas / bandoleira / mochila**, com câmera traseira. Escolha bone/endpoint e ajuste posição, rotação e escala pelos gizmos. Selecione clips e percorra a timeline para conferir movimento. **Salvar perfil** ativa o encaixe; as poses das mãos não mudam.
3. Para a mochila: botão **Mochila de entregas — ajustar nas costas**, ou o atalho **Mochila — encaixe nas costas** no próprio Attachment Studio. A ferramenta procura uma mochila selecionada, na cena ou no prefab PizzeriaModular_Manual. Se não encontrar, arraste o componente DeliveryBagAuthoring para **Mochila de referência**.
4. **Atualizar referência da mochila** captura somente a malha normalizada e seus materiais para a prévia. Salvar também captura a referência escolhida. O perfil fica em `Assets/Piaaria/Resources/Attachments/Profile_DeliveryBackpack.asset`; o prefab de referência fica na mesma pasta. A gameplay continua usando a malha e os materiais da mochila real, não a cópia de prévia.
5. Entre novamente em Play Mode após salvar. Guarde a escopeta com G e vista a mochila com E. Confira em host e cliente, caminhando e na moto, inclusive ambos os itens juntos, entrada tardia, tirar/revestir e troca de mochila. Confira danos/balanço da mochila e que o visual local não invade a câmera FP.
6. Reabra o Studio para confirmar persistência. Teste também pizza/armas nas mãos. Rode `BackAttachmentTests` no Test Runner/EditMode do Editor aberto. Unity/PlayMode não foram executados pelo agente.
7. Faça commit dos perfis e prefab gerados e seus `.meta` para todos os peers usarem os mesmos encaixes. Os scripts já estão na branch.

Compatibilidade: `useBackPose` começa desativado. Abrir a ferramenta não altera o encaixe em jogo; Salvar ativa. Para voltar ao comportamento anterior, desative esse campo no Inspector do perfil. A opção Costas pode salvar poses de outras armas, mas a gameplay atual só guarda a escopeta na bandoleira; isso não cria novas regras de inventário. Prefabs com backpackMount personalizado precisam escolher o bone equivalente na ferramenta. A mochila é apresentada sem carga na prévia; a gameplay ainda aplica seus efeitos cosméticos de carga/dano.
