# P.I.A.R.I.A. — Galeria de UI V2: integração para playtest

Base: main ffe91f54098ef9d595eb2db8ed0731d07dbe809f.
Branch: feat/piaria-ui-galeria-v2. Não fazer merge antes de validar no editor.

## Objetivo
Aplicar o vocabulário gráfico da galeria HTML V2 às interfaces restantes sem substituir a lógica de jogo. A galeria é referência de direção visual, não uma implementação pixel-a-pixel: as estruturas e presenters atuais foram preservados. As 5 telas já aprovadas (menu, lobby, ready room, intermissão, banner) não foram refeitas.

## Implementação
- PiariaGallerySkin: componentes de papel, cards, botões, abas, barras, estados e tipografia; usa o catálogo e o serviço existente de Feel/DOTween.
- Resources/NightIntermissionArt/Gallery*: dez sprites compactos derivados dos assets da galeria V2, com metadados de importação.
- USS específicos: settings/pausa/controles, HUD, loading, TAB, scoreboard, modais, staging, estoque, notificações.
- Presenters dinâmicos: operações (J), entrega/resultado, mochila, receita, tutorial, resultado da noite, preparação de contingência, comanda e paciência.
- HUD e TAB: barras de vida, meta e reputação vinculadas ao estado já replicado; não criam estado de gameplay.
- Mapa: controles e marcadores, sem alterar projeção, zoom, pan ou rota.
- Quadro físico: papel via MaterialPropertyBlock somente para renderer de um único material com propriedade de textura compatível; mantém a lógica e o prefab. Barras 3D mantêm os anchors, progresso, cor de estado e interpolação; troca de arte no canvas já existente.
- Botão pular cutscene respeita a fronteira da assembly de Cutscenes.

## Roteiro para teste
1. Fazer Fetch, checkout da branch e Pull; abrir Unity 6000.3.6f1. Esperar reimportação e verificar Console.
2. Menu -> Configurações: áudio, sensibilidade, escala, qualidade, salvar/restaurar. Lobby -> Ready -> entrar como host e cliente. Confirmar que as 5 telas anteriores não regrediram.
3. ESC: abrir/fechar, controles, recuperação de player/moto, confirmação de saída. Confirmar que input e cursor retornam ao gameplay.
4. HUD: mãos 1/2, dinheiro, mochila, vida, munição, prompts E/F; dano, recuperação, nocaute, morte e espectador.
5. TAB: manter pressionado, meta/reputação 0/50/100%, equipe, efeitos. J: quatro abas (pedidos, reposição, loja, funcionários), scroll e compra com confirmação/rejeição.
6. Cozinha: estoque, ingrediente vazio, mãos, retirada/rejeição, progressos e timers. Comanda física: zoom, urgência, leitura, arquivamento; validar UV da arte e texto. Livro H e tutorial F1.
7. Delivery: selecionar endereço na etiquetagem, mochila vazia/cheia/rasgada, guardar/retirar/repair; selecionar uma/todas as caixas, entrega correta/incorreta/parcial, pagamento e encerramento.
8. Mapa M: alternar expansão, zoom, pan, markers de clientes, rotas e legibilidade.
9. Transições: loading e erro/retry/cancel, pular cutscene quando permitido, vitória intermediária/final/derrota, preparação fallback, toast.
10. Repetir em 1920x1080 e 1280x720, testar texto longo, 4 jogadores e reduzir movimento. Conferir opacidade, clipping, contraste e feedbacks. Não disparar debug na build de release.

## Limitações da validação
A publicação e o diff foram conferidos pelo GitHub. Não foi executado Unity Editor, compilação C# nem Play Mode no ambiente de integração. O resultado visual, os componentes específicos de cada tela, as fontes, os bindings de som e a textura nas UVs físicas precisam de aprovação no editor. O layout atual foi preservado onde a reconstrução total implicaria risco funcional; ícones e composição exclusivos da galeria podem demandar ajuste após captura do jogo. Nenhum merge na main.
