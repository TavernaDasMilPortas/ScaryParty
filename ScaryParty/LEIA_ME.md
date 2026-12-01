# Integração de arte urbana — City Builder

## Instalação
1. No GitHub Desktop, selecione `feat/city-presets-showcase` e faça Fetch/Pull. A integração está na branch, incluindo o commit e988ce0bb6036eb63af7c3e4c319091a00b1cacf.
2. Extraia o conteúdo de `Assets/` deste ZIP na raiz do projeto Unity (a pasta que contém Assets, Packages e ProjectSettings). Preserve a estrutura de pastas.
3. Abra Unity e aguarde a importação dos modelos e texturas.
4. Acesse Tools > Scary Party > Wizards > Cidade > Cidade Modular (Painel de Controle) > Arte urbana. Se necessário, crie/abra o catálogo inicial e vincule ao CityConfig.
5. Clique em Analisar selecionados; depois em Preparar selecionados (Adjusting).
6. Clique em Revisar em cada peça. Confira Antes/Depois, orientação, escala, offset, colisores e anchors. Crie cópias base editáveis dos materiais, ajuste cores e converta pelo preset ativo. Confira as texturas e alpha das flores no Inspector.
7. Use Salvar Ready e avançar. Ready não ativa as regras de geração nem altera available.

## Conteúdo
17 FBX e 9 PNG. Apenas arte e este guia: os scripts atualizados já estão publicados na branch. O importador antigo foi removido deste pacote para não sobrescrever a versão integrada.

## Atenção
A branch ainda não foi mergeada na main. A compilação e a aparência dos modelos ainda precisam ser validadas no Unity. Poste, relógio e antena exigem revisão individual; o personagem tem skinning. As edições de materiais são persistidas imediatamente; as transformações da peça ficam em rascunho até salvar.

Branch: https://github.com/TavernaDasMilPortas/ScaryParty/tree/feat/city-presets-showcase
