# Integrar arte urbana recebida

Os 17 FBX e 9 PNG devem ser colocados em `Assets/Piaaria/CityArt/Incoming` (pacote separado; binários não incluídos neste commit). Preserve a subpasta flores. Faça a integração da main na branch de expansão e valide a compilação antes de usar.

No Builder, crie/abra catálogo inicial e vincule ao CityConfig. Abra Tools > Scary Party > Wizards > Cidade > Cidade Modular (Painel de Controle) > **Arte urbana**. O menu antigo Importar arte urbana recebida agora abre o mesmo Builder; selecione a aba Arte urbana.

1. **Analisar selecionados** calcula encaixes sem gravar. **Preparar selecionados (Adjusting)** grava somente peças sem fonte; sete candidatos vêm selecionados, três exigem revisão manual. Não altera generate, available, composição, colisores, anchors ou IDs.
2. Clique em **Revisar**. O viewport isolado funciona inclusive para props não usados por um preset de prédio. Alterne Antes/Depois para comparar o placeholder de referência com o rascunho; arraste e use scroll para orbitar/zoom. Dourado = referência; verde = colisores; magenta = anchors.
3. Para trocar um FBX ou usar uma peça fora da lista, selecione a peça e o modelo no ObjectField e use **Vincular modelo e encaixar (rascunho)**. Fontes existentes exigem confirmação; overrides de materiais em presets bloqueiam a troca até serem remapeados. Ajuste rotação, escala uniforme, offset e seleção de meshes; o modelo deve caber no volume original.
4. Mapeie slots, crie cópias base editáveis, ajuste cores na aba e converta pelo preset ativo. As cópias editáveis e a conversão persistem assets de materiais imediatamente (não fazem parte do descarte do rascunho de peça). Confira também texturas/alpha no Inspector do material, especialmente as flores.
5. **Salvar rascunho** grava como Adjusting; **Salvar e marcar Ready** exige confirmação e valida bounds. **Salvar Ready e avançar** abre a próxima peça ainda não aprovada. Restaurar placeholder é um rascunho até salvar. Ready não ativa generate nem available automaticamente.
6. A composição inteira permanece disponível na aba Estruturas. O importador compartilha o mesmo draft, assembler, SavePiece, ferramenta de materiais e viewport; a troca de peça respeita a confirmação para descartar alterações pendentes.

Não habilite todas as regras automaticamente. A versão integrada não foi executada no Unity nesta sessão: validar compilação, preview e materiais, inclusive fluxo de salvar/avançar e restaurar.

| FBX | ID | Referência seed X/Y/Z | Ação |
|---|---|---|---|
| bilheteria_cinema | bilheteria | 1.5/2.2/1 | inicial |
| mesa_padaria | mesas | 1.5/.8/1.5 | inicial |
| caixas_mercado | caixote | 1/1/1 | inicial |
| pilha_de_caixas | caixa | 1/1/1 | inicial, dinâmica |
| cone | cone | .4/.7/.4 | inicial, dinâmica |
| pneus_empilhados | pneus | 1/1/1 | inicial |
| vaso | vaso | 1/1/1 | inicial |
| relogio | relogio | 1/1/1 | manual: escala |
| torre_radio | antena | 1/1/1 | manual: roofAnchor |
| poste | poste | .3/6/.3 | manual: Wire a 5.7m |

Complementos: cadeira_padaria (composição), flores_floricultura e flores (materiais com texturas externas), pneu (variante), poste_de_luz (regra independente), personagem (skinning: bake de pose estática ou pipeline de rig), telefone (fora do catálogo novo). Não substituir fachada/identidade obrigatória por adereço sem revisão.

Validar: comparar seed e ruas/endereço antes/depois, checar volumes, colisores e materiais no Builder; habilitar allowPlaceholders somente para ensaio; final com Ready e partes obrigatórias. Testar física Host/Client. Versionar todos os .meta, modelos, materiais, CityPiece e prefabs gerados. Não foi possível compilar Unity nem importar/visualizar FBX neste ambiente.
