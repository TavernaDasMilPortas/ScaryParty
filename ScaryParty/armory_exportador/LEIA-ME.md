# Armory — exportador local

Requer **Blender 5.x** e o repositório ScaryParty na branch `fix/armory-combat-integration`.

1. Faça fetch e checkout da branch. Feche a Unity ou saia do Play Mode.
2. Extraia este ZIP fora de Assets e execute `Exportar.bat`. Cole o caminho da pasta do repositório ou da Unity interna (a ferramenta reconhece ambas).
3. O exportador encontra Blender em PATH ou na pasta padrão. Se necessário, informe o caminho de `blender.exe`.
4. Os quatro modelos e três clipes serão colocados em `Assets/Piaaria/Art/Combat/Imported`. A cópia só é feita quando todos os sete FBXs forem exportados.
5. Abra a Unity e, após compilar, use **Tools > Scary Party > Armas > Armory Studio > Instalar / atualizar animações**.
6. Na mesma janela abra **Encaixe / rig** para cada arma e **Pizza**. Escolha o contexto de mão, o bone, e ajuste com o Attachment Studio. Salve. O prefab Armory possui `Slot_1` a `Slot_4`; os perfis possuem `stationSlotPose`.
7. Teste host e cliente usando a mesma branch e faça commit dos FBXs e todos os assets gerados pela Unity, inclusive `.meta`.

A ferramenta exporta as malhas avaliadas (incluindo modificadores), não altera os .blend originais e recorta cada Action ao seu intervalo real. O relatório JSON fica junto dos FBXs. Os tamanhos e pontos de grip iniciais são aproximações para calibrar. Não foi possível executar Blender ou Unity neste ambiente, por isso o exportador e o instalador necessitam de validação local.

Documentação adicional na branch: `ScaryParty/Docs/Experience/ArmoryIntegration.md`.
