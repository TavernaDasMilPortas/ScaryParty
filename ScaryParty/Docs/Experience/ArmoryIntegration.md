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
