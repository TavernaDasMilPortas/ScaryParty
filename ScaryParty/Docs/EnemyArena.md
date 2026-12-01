# Arena de inimigos — 29/11/2026

Branch: `codex/enemy-arena-animations`. Base: `1abc6407541cfad61c64a43f6ffae2dd4a2c5d56`.

## Como abrir
1. Faça Fetch e checkout da branch. Aguarde a Unity terminar de importar e compilar.
2. Fora de Play: `Tools > Scary Party > Inimigos > Preparar e abrir Arena de Combate`.
3. O comando cria os controllers, materiais URP, prefabs e a cena `Assets/Piaaria/EnemyArena/EnemyArena.unity` usando as APIs do Editor, preservando os GUIDs dos assets gerados em novas execuções.
4. Pressione Play. Selecione `Arena — controles no Inspector`, escolha personagem e clique em `Spawnar selecionado`.
5. Clique no Game para controlar. ESC libera o mouse para o Inspector. WASD move, Shift corre, Espaço pula; 1/2 selecionam pistola/escopeta de diagnóstico; botão esquerdo atira, direito aproxima a mira, R recarrega.

## Entrega
- Sete variantes exportadas dos arquivos fornecidos, com rig Generic de 16 ossos.
- Treze takes por modelo: Idle, Walk, Run, Attack, Hit, Death, LungePrep, Lunge, Recover, BlinkOut, BlinkIn, RoofPrep, Land.
- Locomoção original aproveitada, fechamento dos ciclos e intervalo de exportação limitado. Zumbis usam caminhada acelerada no estado Run porque não foi fornecida corrida.
- Novos movimentos são uma primeira versão procedural para revisão artística.
- Influências ausentes corrigidas somente nas cópias exportadas, copiando pesos do vértice válido mais próximo ou, em uma malha inteiramente sem pesos válidos, usando o osso deformador mais próximo. Contagens em `Models/export_report.json`. Originais preservados no ZIP em `Tools/EnemyArena/Source`.
- Spawn, agressividade, seleção por tiro, preview isolado de clipe, retomada da IA, vida/munição infinitas, restauração e limpeza via Odin.
- Chão, paredes, plataforma e NavMesh construído ao iniciar Play.
- Usa `MonsterNpcController` real e `ThirdPersonController` real. Armas e vida do jogador são um adaptador de diagnóstico local via `IDamageable`: não testam rack, inventário, mochila ou RPCs das armas da campanha.
- Conversão de civis usa o serviço real de zumbis (chance/cooldown/teto), com alvos de teste.
- Host local isolado em loopback, porta 7798. Não oferece clientes remotos nem valida sincronização multiplayer. O catálogo visual da campanha não é substituído.

## Testes manuais necessários
- Abrir menu, verificar Console, Play, movimentação, câmera, disparo e restauração.
- Spawnar cada uma das sete variantes e verificar orientação, escala, materiais e os 13 clipes no preview.
- Lobisomem: preparar bote, avançar, recuperar e respeitar parede. Atirar durante o bote.
- Fantasma: perseguir e teleportar diante do obstáculo, sem terminar dentro dele.
- Vampiro: habilitar telhado, spawnar e provocar; verificar descida/aterrissagem.
- Zumbi: criar civil perto dele e observar conversão. A chance é 50%, então um golpe não garante conversão.
- Desligar vida infinita, receber dano e restaurar após nocaute.
- Limpar e repetir; sair e entrar em Play para verificar limpeza de sessão.

## Validação executada e limites
Blender 5.3 abriu os originais e exportou sete FBXs. Reimportação verificou 13 Actions e 16 ossos por modelo, influências válidas nos vértices exportados e avaliação finita de geometria no início/meio/fim dos clipes. Foram renderizadas imagens de inspeção. Evidência: `Tools/EnemyArena/Evidence/FBX_Verification.json`.

Unity/PlayMode/build NÃO executados. A cena e os assets derivados são materializados pelo comando de Editor acima. Revisar visualmente especialmente pesos corrigidos, contato dos pés, poses procedurais e momento do golpe antes de levar à campanha. A compilação contra assemblies Unity também depende da abertura local do projeto.
