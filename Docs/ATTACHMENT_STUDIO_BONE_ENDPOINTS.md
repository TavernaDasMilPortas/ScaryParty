# Attachment Studio — calibração compartilhada (Head / Tail)

## Uso rápido na Unity
1. Abra Tools > Scary Party > Wizards > Personagem & Interação > Attachment Studio.
2. Escolha o CharacterVisual correto. Clique **Gerar estimativas** uma vez. Isso cria um asset BoneEndpointProfile por prefab, com os bones dos SkinnedMeshRenderers e seus ancestrais. Não altera o prefab.
3. Ative Show Skeleton. Clique no Head, Tail ou segmento; Ctrl+clique favorece Tail em juntas sobrepostas. Alt+arrastar orbita, Shift/botão do meio faz pan. Scroll aproxima.
4. Escolha Head, Center, Tail, Custom ou Socket. Para Tail/Center use o perfil compartilhado, ou desmarque para editar apenas o item. Selecione um perfil de apresentação e salve para aplicar em gameplay.
5. Os gizmos Move/Rotate/Scale ajustam os offsets do objeto (alças X/Y/Z; rotação por arraste aproximado, não um anel de rotação). Os campos numéricos continuam disponíveis.
6. Para criar um socket reutilizável, selecione a âncora, informe o nome e clique **Salvar âncora como socket**. O ponto salvo é a âncora, não o offset do item.

## Extremidades reais do Blender
A partir da raiz do repositório, no PowerShell:
```powershell
cd Tools/AnimationStudio
python studio.py inspect SourceModels/personagem.blend --output WorkScenes/rig-personagem.json
```
Substitua o caminho pelo arquivo fonte real do mesmo rig/pose de repouso usado no prefab. Node/npm não são necessários para inspect. Se Blender não for encontrado, use --blender antes de inspect.

No Attachment Studio clique **Importar JSON** e selecione rig-personagem.json. O importador compara os Heads de nomes únicos, estima a transformação Blender → espaço raiz Unity (permutações de eixos, sinais, escala uniforme e translação) e rejeita ajuste com erro RMS acima da tolerância. Em rig planar ou simétrico, pode haver orientações ambíguas; escolha o mapeamento correto explicitamente. Não aceite uma conversão que não corresponda ao seu FBX. Exportações com rotação arbitrária, pose diferente ou escala não uniforme podem não ser calibráveis por esse método.

Tails verdes = Blender; laranja = estimativa pela hierarquia; lilás = ajuste manual. Um bone sem Tail confiável mostra apenas Head. Estimativa de bone terminal/ramificado extrapola o segmento anterior e não comprova o comprimento real. Importação incompleta mantém valores anteriores dos bones não encontrados; confira o relatório.

Perfis existentes não são migrados em massa. Um encaixe salvo com useSharedTail usa a calibração compartilhada; alterações nesse asset passam a afetá-lo. Perfis legados continuam usando tailLocal, Head/Tail/Custom mantêm valores enum 0/1/2. No runtime, caso o bone não seja encontrado, o encaixe antigo da mão permanece. Primeira pessoa continua usando âncoras da câmera.

## Checklist Edit Mode
- Abrir personagem real, gerar estimativas, conferir os Tails terminais e ramificados.
- Importar JSON do mesmo rig, conferir cobertura, erro e extremidades em vistas frontal/lateral.
- Selecionar cada mão, testar Head/Center/Tail, animação, gizmos, salvar/reabrir e Undo.
- Criar socket, selecionar outro item e reutilizá-lo; confirmar gameplay remoto com dois clientes.
- Executar BoneEndpointTests no Test Runner (ou conforme infraestrutura de testes do projeto).
- Validar que nenhum prefab foi modificado e que o perfil de calibração e seu .meta entram no Git.
