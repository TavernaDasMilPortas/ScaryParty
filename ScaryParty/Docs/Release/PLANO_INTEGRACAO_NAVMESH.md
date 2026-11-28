# Integração de navegação procedural

## Objetivo
Eliminar coleta global de colisores, superfícies concorrentes e rotas falsamente válidas. Preservar a arquitetura NGO, o grafo de trânsito/entrega, prefab e materiais.

## Implementação desta revisão
1. Um único NavMeshData por cidade: fontes exteriores (Streets, Blocks, Intersections) e interiores (PizzeriaRoot, inclusive instância NGO sem pai) são coletadas separadamente e assadas juntas, para evitar costura artificial nas portas. Superfícies legadas nestas raízes são desativadas. A malha é descartada na regeneração.
2. Ruas e calçadas são classificadas pelos submeshes reais; faixas usam volumes da entidade PedestrianCrossing. Obstáculos estáticos não produzem superfícies caminháveis. Triggers, agentes, rigidbodies móveis e pequenos objetos identificados na pizzaria são excluídos. Portinhola automática abertura é excluída do bake; preservar seu controlador físico. Colisores físicos não são modificados.
3. Áreas Road, Sidewalk, Crosswalk, BuildingEntrance e PizzeriaInterior cadastradas. Pedestres não usam Road; monstros mantêm máscara ampla. BuildingEntrance fica reservada para futura autoria explícita. Raio inicial 0,35 (coerente com cliente), degrau 0,30, voxel 0,10; altura mantida 2 m até medir rig.
4. Runtime espera instância NGO e publica após bake assíncrono. CustomerSpawner não reconstrói superfície paralela. Amostras e recuperação do motor têm limites menores e filtro vertical. Validação usa âncora de entrada real e caminhos completos.
5. Odin: diagnóstico no Studio e validador com status, rebuild e 20 seeds reais, sem alterar a seed do asset. A bateria deixa a última cidade gerada na cena.

## Testes de aceitação (executar na Unity)
- Edit Mode: abrir GameScene, Quick Rebuild City; inspecionar piso com Physics Debugger e NavMesh visível. Verificar que telhados e bancadas não são azuis, que portas e corredores são contínuos, e que chão global não é fonte. Testar rotação 0/90/180/270.
- Rodar 20 seeds no validador, exigir rotas completas entre todas as entradas e a pizzaria. Repetir com cidade pequena/média/grande. Conferir que não há dados duplicados após 5 rebuilds.
- Host + cliente/late join: confirmar status Built, contagem de fontes e uma única malha; verificar spawn, filas, mesas, funcionários, monstros e travessias. Testar regeneration durante loading.
- Testar física e path nas portas, balcões em L, cadeiras e passagens de 0,8–1,2 m. Ajustar colisores autorados individualmente, não reduzir raio para mascarar obstáculos.
- Praça/quadra: classificar novos pisos e obstáculos por fonte real; validar portões, bancos, árvores e grade. Não assumir que o pacote de expansão está integrado.
- Medir tempo de coleta/bake e alocação nas três escalas. Não declarar otimização sem Profiler.

## Limites e próximos passos
Prefab/cena binários não foram alterados nem inspecionados visualmente. Classificação de alguns objetos legados usa nomes e requer validação local; objetos novos devem receber papel explícito no futuro. Carving de estações existentes continua ativo quando necessário; auditar eventuais caixas antigas, pontos de trabalho/filas e colchão de altura do piso. A ferramenta não inclui viewport própria nem edição automática destrutiva dos colliders. Não substituir NavMesh por A*. Não há teste Unity executado nesta revisão remota.
