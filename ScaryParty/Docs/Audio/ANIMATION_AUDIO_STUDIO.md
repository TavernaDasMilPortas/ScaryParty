# Animation & Audio Studio — primeira versão

## Guia de sonoplastia

1. No Unity 6000.3.6f1, abra **Tools > Scary Party > Audio > Animation & Audio Studio**.
2. O catálogo é preenchido automaticamente a partir dos assets da Unity. Use **.blend** para localizar os arquivos Blender, **Jogador** para clipes da camada base do Animator do jogador, **Projeto** para Piaaria ou **Todos** para incluir assets de terceiros. Atualizar catálogo não reimporta nem altera os modelos.
3. As fontes personagemanda.blend, personagemcorrendo.blend e personagempreparando.blend têm entradas que apontam para os FBXs de gameplay Walk, Run e Prepare. Selecione as entradas [gameplay], não o clipe original [preview]. cutscene2.blend e Smoke01.blend também aparecem; sua importação e seus clipes são verificados na Unity. Sem clipe importado, o Studio indica o motivo em vez de criar uma animação fictícia.
4. Escolha o clipe, use Reproduzir/Pausar, os botões de frame e o slider para localizar o contato do pé. Arraste WAV/OGG importados no Project diretamente sobre a timeline ou clique em Adicionar som neste frame. Vários arquivos no mesmo evento são variações aleatórias, não camadas simultâneas. Clique/arraste o marcador para ajustar. Use Duplicar/Excluir e Ctrl+Z para desfazer.
5. Edite categoria, volume, pitch, probabilidade e variantes no inspector. O botão Ouvir som isolado e a reprodução da viewport usam o preview bruto da Unity (não simulam mix, pitch, probabilidade ou espacialização; podem não funcionar se a API interna mudar).
6. Clique Salvar perfil. O perfil padrão é Assets/Piaaria/Resources/AnimationAudio/PlayerAudioProfile.asset. Versione esse asset e os novos arquivos de áudio com seus .meta; não modifique FBXs, Animator Controllers ou prefabs.
7. Teste Walk e Run em gameplay com host e cliente. Desative **Áudio no gameplay** para voltar ao comportamento anterior. Não há sons novos até preencher os eventos.

## Arquitetura e escopo

- AnimationAudioProfile guarda referências de clipe/áudio, fase normalizada, duração/FPS de autoria e variações. Não escreve AnimationEvents nos modelos.
- AnimationAudioPlayer é um MonoBehaviour cosmético na raiz de PlayerArmature; observa o Animator já vinculado pelo OwnerNetworkAnimator, com fallback serializado. Não muda rede, estados, controladores, cenas, rig nem processos de importação. O wizard existente regenera o filho CharacterVisual, não a raiz; confirmar em teste após regeneração.
- A camada base é a única habilitada no runtime nesta versão; usa clipe dominante, histerese, fase normalizada do estado, supressão de transições, limites de vozes e de distância, e pool local encaminhado ao grupo SFX do AudioMixerJuninho. Sem eventos ou com perfil desabilitado, não cria fontes. Não envia RPC por passo. Remote/host dependem de animação sincronizada existente. A fase de BlendTree é aproximação, não tempo exato individual; validar especialmente Walk/Run intermediários. Eventos na entrada do estado ou durante transições podem ser omitidos deliberadamente. Não há integração automática de NPCs/monstros/cutscenes/upper-body. O catálogo inclui esses clipes para preview/autoria, com indicação explícita de ausência de integração.
- A janela usa EditorWindow/IMGUI e PreviewRenderUtility com modelo importado, sem dependência adicional e sem instanciar prefab de gameplay. Marcadores simples com snap de frame, não waveform ou trilhas múltiplas. O MVP usa one-shots; loops de áudio contínuo, superfícies e preview de mix final são extensões.
- O perfil alternativo pode ser editado mas não é lido pelo jogador por padrão. Perfil padrão vazio é intencional; não há áudios autorais no repositório examinados para configurar.
- Se o clipe mudar de duração/FPS, há aviso de revisão; mudanças de pose com mesma duração/FPS não são detectáveis automaticamente. Se o identificador do subasset mudar, a referência pode ficar nula; o Studio indica eventos órfãos; reatribua no Inspector do asset.

## Validação a executar localmente

- Compile na Unity, confirme que o menu existe e execute Tools > Scary Party > Audio > Validar relógio de eventos (8 verificações de fase).
- Teste catálogo .blend: os cinco arquivos atuais devem aparecer, mesmo se a importação falhar. Teste modelo, reprodução, frame, drag/drop, Undo, persistência, referências nulas, reimportação de FBX e regeneração do visual.
- Configure dois one-shots de teste em Walk e Run nos frames de contato reais; valide Idle, caminhada, corrida, mudanças de velocidade, arma, pulo, sentar, preparo, moto, morte/respawn e troca de cena; confira se não há passos duplos nem sons no lobby.
- Teste host + cliente, distância, volume SFX e desligamento global. Teste preview em Edit Mode e ausência de objetos temporários na cena.
- Compare prefab PlayerArmature: única mudança esperada é o componente de áudio aditivo. Nenhum outro sistema preexistente deve ser alterado.
- Rollback imediato: desmarcar Áudio no gameplay; rollback de código: reverter o commit da feature. Nunca fazer merge automático.

Testes Unity, sincronismo real e audição precisam ser executados em uma instalação Unity; não foram validados por inspeção do código no GitHub.

## Biblioteca de áudio integrada

Na coluna esquerda, selecione a animação na aba **Animações** e depois abra **Biblioteca de áudio**. A animação, o frame e a timeline permanecem no painel direito. A biblioteca pesquisa automaticamente AudioClips importados no AssetDatabase, incluindo assets próprios, ThirdParty e pacotes visíveis; não copia nem modifica arquivos de áudio. Busca por nome, caminho e etiquetas; os filtros de origem e categoria são opcionais, e categorias são inferidas pelo nome/caminho. **Todos** inclui os clipes sem classificação. Os resultados são paginados em 50 itens para reduzir o custo do editor. Ao importar um som novo, a biblioteca é invalidada pelo evento projectChanged e atualiza ao abrir a aba; há também Atualizar manual.

- **Ouvir** reproduz o áudio bruto no preview e **Parar** interrompe; ↗ localiza o asset no Project.
- **+** cria um evento com aquele áudio no frame atual. Arrastar o nome para a timeline cria o evento no frame de soltura.
- Marque vários sons para **Inserir no frame** (um evento com variantes aleatórias), ou **Adicionar ao evento selecionado** (preserva os sons existentes e evita referências duplicadas). A seleção permanece entre filtros e páginas; Limpar seleção a remove. Arrastar um som marcado leva toda a seleção; arrastar um não marcado leva apenas ele.
- Salve o perfil normalmente. As ações de inclusão utilizam Undo. Nenhuma alteração de runtime ou prefab é necessária para esta biblioteca.

Validação local adicional: abrir Biblioteca, filtrar Passos/Terceiros, ouvir, parar, inserir no frame, arrastar para outro frame, adicionar variantes a um evento, desfazer, salvar/reabrir, importar/remover um áudio e confirmar a atualização do catálogo. Testar a listagem de assets de pacotes e o preview na Unity 6000.3.6f1.
