# Integrar arte urbana recebida

Os 17 FBX e 9 PNG devem ser colocados em `Assets/Piaaria/CityArt/Incoming` (pacote separado; binários não incluídos neste commit). Preserve a subpasta flores. Faça a integração da main na branch de expansão e valide a compilação antes de usar.

No Builder, crie/abra catálogo inicial e vincule ao CityConfig. Use Tools > Scary Party > Wizards > Cidade > Importar arte urbana recebida. Analisar encaixes não grava assets. Aplicar selecionados grava as peças sem fonte via CityStructureAuthoring.SavePiece; mantém os IDs, referências, colisores, anchors, rotações de composição, física e regras generate. Sete candidatos vêm selecionados; três exigem revisão manual. O encaixe é proporcional, não deforma o modelo. Use o Builder para conferir orientação, materiais, alpha das flores e marcar Ready. Não habilite todas as regras automaticamente.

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
