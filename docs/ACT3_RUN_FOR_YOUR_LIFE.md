# Ato 3 — Run for Your Life

Perseguição em primeira pessoa, à noite, por um caminho de mármore que **se constrói enquanto o jogador corre**. As lajes sobem da fenda e encaixam lá na frente, dentro da névoa, sobre um vale de ruínas gigantes: colunas coríntias do tamanho de prédios (umas tortas, outras partidas), esferas de mármore, dunas e grama clara. O **Anjo Corrompido** vem logo atrás, sempre à vista, e o caminho desmorona para dentro da fenda logo atrás dele. Ele invoca os obstáculos do próprio caminho: colunas que tombam, buracos que se abrem e o chão que sobe. No fim fica o **templo**, com a porta cheia de luz. O jogador atravessa a luz e cai no Ato 4, *Up is Down*.

**Estética (a mesma do resto do jogo):**
- PS1/Quake: tudo low-poly, texturas de pixel com filtro *nearest*, resolução interna de 50%.
- **Noite com luz divina**: céu estrelado com a lua atrás do jogador, névoa prateada, imagem quase monocromática (saturação −42). O dourado aparece só no que é divino: as juntas das lajes enquanto se montam, os avisos, os selos e o templo.
- Inspiração: templos da Grécia antiga (estilobato em degraus, colunatas, frontão) e um vale de ruínas gigantes na névoa.
- Tudo gerado em código, sem assets externos.

---

## Como testar

1. No Unity, abra o menu **WRATH > Criar Ato 3 (Run for Your Life)**. Ele cria (ou recria) a cena `Assets/_Wrath/Scenes/WRATH_Act3_RunForYourLife.unity` com a iluminação da noite e a põe no fim do Build Settings (a arena com o menu principal continua sendo a primeira).
   - Uma cena criada com a versão antiga (o corredor vermelho) também funciona: o `ChaseAtmosphere` troca céu, lua, névoa e pós-processamento em runtime. Recriar só deixa a cena igual ao que se vê em jogo.
2. Use **WRATH > Jogar Ato 3** para abrir a cena e dar Play.
3. Com a cena na build, o menu principal ganha o botão **ACT III**.
4. Antes de uma build, rode **WRATH > Utilitários > Gerar Materiais do Ato 3** (o **Criar Ato 3** já faz isso). Os materiais ficam em `Resources/Act3`, e a build não perde variantes de shader.
5. Para testar um trecho, use o objeto `Act3Director` da cena:
   - **Skip Intro**: começa já correndo, sem a queda.
   - **Debug Start Chunk**: começa num módulo (31 = Up is Down, 33 = o templo).
   - **Seed**: muda o cenário do vale e o sorteio dos padrões.

**Controles (teclado / gamepad):**

| Ação | Teclado | Gamepad |
|---|---|---|
| Correr | automático | automático |
| Trocar de faixa | A / D | analógico esquerdo |
| Acelerar um pouco | W | analógico esquerdo |
| Segurar a corrida (o anjo chega mais perto) | S | analógico esquerdo |
| Pular (buraco, chão subindo; perto de uma coluna caída vira **vault**) | Espaço | A |
| Slide (impulso de velocidade) | Ctrl ou C | B |
| Queda rápida no ar | Ctrl ou C | B |
| Dash para a frente e para o lado (gasta estamina) | Shift | LB |
| Olhar para trás (segurar) | Q | R3 |
| Pausa | Esc | Start |
| Tentar de novo do último selo | R | Select |

As armas ficam guardadas durante a perseguição: o Ato 3 não tem combate.

---

## Fluxo do nível

| Tempo aprox. | Distância | O que acontece |
|---|---|---|
| 0–4 s | queda | Fade do preto. O jogador cai do céu noturno atravessando três camadas de nuvem cinza, olhando para baixo. Lá embaixo o caminho se monta a partir do ponto de pouso, para os dois lados. Vento e névoa. |
| 4 s | 7 m | Aterrissa **já correndo**: afundada de câmera, tremor, poeira e lascas de mármore, 0,15 s de câmera lenta. As nuvens somem. |
| 5–6 s | ~25 m | O anjo mergulha do céu atrás do jogador (do lado da lua) e pousa no caminho. Trovão. Título **ACT III / RUN FOR YOUR LIFE**. A partir daqui, o caminho desmorona atrás dele. |
| 6–20 s | 72–264 m | Tiers 1 e 2: um obstáculo de cada vez, depois em pares. |
| | 276 m | **Selo 1** (checkpoint): portal de colunas com braseiros de fogo branco. O anjo recua por um instante. |
| 20–35 s | 288–480 m | Tiers 2, 3 e 4. |
| | 492 m | **Selo 2** (checkpoint). |
| 35–50 s | 504–744 m | Tiers 4 e 5: as três faixas fechadas, só passa pulando ou numa faixa só. |
| 50–55 s | 744–792 m | **Up is Down**: a subida até o templo. Esferas e tambores de coluna flutuam para cima, as rachaduras do chão brilham, a gravidade cai para 60% nos últimos 50 m e a câmera balança. A névoa clareia. |
| ~54 s | 776 m | O templo desperta: a porta clareia, o anjo grita (ele não pode entrar). |
| ~55 s | 807,5 m | O jogador sobe a escadaria e atravessa a porta de luz. Tudo fica branco, a câmera gira 180° e a luz vira escuro. Título **ACT IV / UP IS DOWN**. |

**Sem tela de carregamento:**
- O caminho é montado em código a partir de módulos em pool. Os módulos de 24 m nascem desmontados 150 m à frente e são reciclados 90 m atrás do jogador e do anjo.
- Para ligar ao Ato 2: o fim do Ato 2 carrega esta cena com `SceneManager.LoadSceneAsync` enquanto o jogador ainda cai, e ativa a cena no preto. Esta cena começa no mesmo estado (em queda, no preto, com vento), então o corte não aparece.

---

## 1. Arquitetura

```mermaid
flowchart LR
    Director["Act3Director<br/>fluxo, queda, selos, desmoronamento, templo"] --> Spawner["ChunkSpawner<br/>pool, frente de montagem"]
    Director --> Runner["ChaseRunner<br/>camada de corrida do jogador"]
    Director --> Angel["BossPursuitAI<br/>perseguição com rubber band"]
    Spawner --> Chunk["PathChunk / PathTile<br/>peças que sobem e caem"]
    Spawner --> Patterns["ChunkPatterns<br/>padrões por tier"]
    Spawner --> Obst["SummonedObstacle<br/>pool por tipo"]
    Kit["TempleKit / ObstacleKit<br/>malhas e texturas"] -.-> Chunk
    Kit -.-> Obst
    Telegraph["ObstacleTelegraphSystem<br/>quando avisar e acontecer"] --> Obst
    Telegraph --> Angel
    Runner --> Motor["PlayerMotor<br/>autoRun, pulo, slide"]
    Runner --> Cam["PlayerCamera<br/>FOV, inclinação, balanço, olhar para trás"]
    Angel --> Runner
    Atmos["ChaseAtmosphere<br/>céu, lua, névoa, pós"] -.-> Runner
    Audio["ChaseAudio<br/>som reativo à distância"] -.-> Angel
    HUD["ChaseHUD<br/>distância, proximidade, fade"] -.-> Runner
```

| Classe | Arquivo | Responsabilidade |
|---|---|---|
| `Act3Director` | `Scripts/Act3/Act3Director.cs` | Implementa `IGameFlow` (o menu de pausa e as configurações funcionam iguais). Cuida da queda de entrada, da aterrissagem, do mergulho do anjo, da linha de desmoronamento, dos selos, da zona Up is Down, do templo, da morte, do "tentar de novo" e do título do Ato 4. |
| `ChaseTuning` | `Scripts/Act3/ChaseTuning.cs` | Todos os números de game feel num lugar só, editáveis no Inspector do diretor, com o ajuste por dificuldade. `Version` reseta os valores de cenas salvas com o tuning antigo. |
| `ChaseRunner` | `Scripts/Act3/ChaseRunner.cs` | Camada de corrida no jogador. Configura o `PlayerMotor` (autoRun, eixo do caminho). Cuida da curva de velocidade, do vault, do pulo automático no PILGRIM, do olhar para trás, do tropeço, do resgate do buraco, da regeneração, do "preso", do *near miss* e dos extras de câmera. |
| `BossPursuitAI` | `Scripts/Act3/BossPursuitAI.cs` | O anjo, com o modelo e as poses do `AngelVisual`. Mergulha do céu, faz o rubber band, dá rasantes pelos lados, quebra os obstáculos por onde passa, faz o gesto de invocação, dá o bote da captura, recua no selo e para na frente do templo. |
| `ChunkSpawner` | `Scripts/Act3/ChunkSpawner.cs` | Pool de módulos por estilo e de obstáculos por tipo. Coloca os módulos à frente, move a frente de montagem, aplica a linha de desmoronamento, recicla atrás e segue o roteiro com seed determinística (o checkpoint recria o mesmo caminho). |
| `PathChunk` / `PathTile` / `Floater` | `Scripts/Act3/PathChunk.cs` | Um módulo de 24 m e as peças dele. Cada peça (laje, borda, coluna, frontão) nasce escondida, sobe da fenda quando a frente de montagem passa, encaixa com as juntas acesas e cai na fenda atrás do anjo. |
| `TempleKit` | `Scripts/Act3/TempleKit.cs` | Arte procedural PS1: texturas de pixel (lajes irregulares, cantaria, mármore, fuste com caneluras, areia, grama, rachadura, selo), materiais e as malhas de cada estilo de módulo, do vale e das nuvens da queda. |
| `ObstacleKit` | `Scripts/Act3/ObstacleKit.cs` | Malhas e caixas de colisão dos 5 obstáculos. |
| `ChunkPatterns` | `Scripts/Act3/ChunkPatterns.cs` | Os padrões por tier (espelháveis) e o roteiro dos 34 módulos. |
| `SummonedObstacle` | `Scripts/Act3/SummonedObstacle.cs` | Estados `Dormant → Standing → Telegraph → Emerging → Active → Broken/Collapsed`. Montagem, aviso, queda/subida/abertura, colisão analítica, *near miss* e quebra. |
| `ObstacleTelegraphSystem` | `Scripts/Act3/ObstacleTelegraphSystem.cs` | Decide quando cada obstáculo avisa e acontece, pelo tempo até o jogador chegar. Pulsa as juntas em volta, toca o ronco e avisa o anjo para fazer o gesto. |
| `ChaseAtmosphere` | `Scripts/Act3/ChaseAtmosphere.cs` | Céu `WRATH/TempleNight`, lua, luz ambiente, névoa e pós-processamento reagindo ao perigo, à luz do templo e ao branco final. |
| `ChaseAudio` + `ChaseSynth` | `Scripts/Act3/ChaseAudio.cs`, `ChaseSynth.cs` | Música com filtro passa-baixa pela distância do anjo, batimento cardíaco, coro do anjo, vento, passos e sons de pedra, sintetizados em 22 kHz (lo-fi PS1). |
| `ChaseHUD` | `Scripts/Act3/ChaseHUD.cs` | Distância até o templo, barra de proximidade do anjo, avisos ("CLOSE CALL", "SEAL", "DON'T STOP") e o fade (preto na entrada, branco no templo). |
| `ChaseFx` | `Scripts/Act3/ChaseFx.cs` | Partículas: poeira, lascas de mármore, linhas de velocidade e brilhos dourados. |
| `TempleNight.shader` | `Shaders/TempleNight.shader` | Céu: estrelas, lua com halo, faixas de névoa e o feixe do templo no horizonte. O horizonte tem a cor da névoa, então o chão some nele sem emenda. |
| `Act3SceneBuilder` | `Editor/Act3SceneBuilder.cs` | Menus **Criar Ato 3** e **Jogar Ato 3**. Monta a cena (lua, jogador, diretor, anjo, Volume) e salva os materiais em `Resources/Act3`. |

**Mudanças no código existente.** Todas mantêm o padrão antigo, então a arena do Ato 1 joga exatamente como antes:
- `PlayerMotor`:
  - `autoRun` (frente e lado tratados separadamente), `MoveSpace` (eixo do caminho), `SpeedScale`, `GravityScale`.
  - Slide com `slideBoost`, `slideDecay`, `slideMaxTime`, `slideNeedsPress`, `slideCooldown` e `slideStrafeControl`.
  - Slam que mantém o momento no autoRun.
  - Novos métodos: `TryJump`, `SetVerticalSpeed`, `SetHorizontalVelocity`, `ForwardSpeed`.
- `PlayerCamera`: `ExtraFov`, `ExtraRoll`, `ExtraPitch`, `ExtraYaw` (olhar para trás), `ExtraOffset`, `HeadBobScale` e `LimitYaw`.
- `PlayerHealth`: `TakeDirectDamage` (ignora os i-frames do dash: obstáculo é parede, não ataque) e `Kill`.
- `WrathInput`: `CombatEnabled` (desliga só as armas) e `LookBackHeld` (Q / R3).
- `WrathMenu`: usa a interface `IGameFlow`, implementada pelo `GameDirector` e pelo `Act3Director`. Ganha o botão **ACT III** quando a cena do Ato 3 está na build.
- `WrathHUD`: `SetWeaponPanelVisible`.
- `WrathArenaBuilder`: `CreatePlayer`, `CreateGoreSystem`, `EnsureFolder` e `PersistTextures` viraram `internal`, para o construtor do Ato 3 reaproveitar.

**Vida de um módulo:**
1. Sai do pool com `Place(índice)`, 150 m à frente, com todas as peças escondidas (as lajes das faixas mantêm a colisão: se o jogador chegar antes da montagem, não cai).
2. Recebe os obstáculos do padrão, em `Dormant`.
3. A frente de montagem (105 m à frente do jogador) passa: as peças sobem da fenda, em ordem de z.
4. As colunas que vão tombar também sobem e ficam de pé na beira (`Standing`).
5. Cada obstáculo avisa e acontece no tempo certo (seção 2, *Aviso*).
6. O jogador passa. O anjo passa por cima e quebra o que sobrou.
7. A linha de desmoronamento passa: as peças caem na fenda girando.
8. O módulo volta ao pool quando está 90 m atrás do jogador e do anjo.

---

## 2. Game feel: a matemática

### O caminho que se constrói

- **Frente de montagem**: `z_frente = max(z_frente, z_jogador + 105 m)`. Só anda para a frente.
- Cada peça, quando a frente passa por ela:
  - espera `0–0,22 s` (lajes), `0,12–0,32 s` (bordas) ou `0,2–0,55 s` (colunas e telhado, mais o atraso próprio da peça: o telhado do templo vem depois das colunas);
  - sobe de 12–20 m abaixo (colunas: 22–32 m), deslocada para o lado e para trás, girando até 55°;
  - posição com *ease-out-back* (`s = 0,9`), rotação com `1 − (1 − k)³`, em `1,15–1,5 s` (colunas `1,5–1,9 s`);
  - as juntas acendem em dourado durante o voo e apagam em 1,6 s depois de encaixar (smoothstep).
- Resultado: a 13–17 m/s o caminho está completo uns 75 m à frente. A névoa vai de 24 a 165 m, então a montagem é vista ao longe, nunca na cara do jogador.
- **Na queda de entrada** a região montada cresce a partir do ponto de pouso para os dois lados: raio = `smoothstep(0,12; 0,92; k) · 105 m`, com `k` = quanto da queda já passou.
- **No checkpoint** o caminho perto (60 m atrás, 72 m à frente) já aparece montado.

### Desmoronamento

- A linha de desmoronamento segue o anjo: `z_alvo = min(z_anjo − 1,5 m; z_jogador − 3 m)`.
- Quando o anjo chega, a onda varre o caminho de 60 m atrás até ele a 70 m/s. Depois o acompanha.
- A linha só anda para a frente, e para enquanto o anjo segura o jogador ou durante a saída.
- Cada peça atrás da linha cai com velocidade inicial aleatória, gravidade de 22 m/s² e giro de 60–200°/s, e some em 2,6 s. Poeira e lascas a cada 0,09 s e um ronco a cada ~1,1 s na linha.

### Velocidade (curva de aceleração)

- `v_base(p) = 13 + 4 · s(p)` m/s.
  - `s(p) = p²(3 − 2p)` (smoothstep).
  - `p` = distância percorrida / 807,5 m.
- W multiplica por 1,08. S multiplica por 0,70.
- Para a frente: acelera 30 m/s² e freia 20 m/s². O excesso do slide e do dash some suave.
- De lado: até 8,5 m/s com 75 m/s². Trocar de faixa (2,4 m) leva cerca de 0,38 s.
- No ar mantém a velocidade para a frente; controle lateral de 40 m/s².

### Pulo e vault

**Pulo:**
- `v_y = 12 m/s`, `g = 42 m/s²`.
- Altura de 1,71 m e 0,57 s no ar: 7,4 m a 13 m/s, 9,7 m a 17 m/s. Um buraco tem 4 m, então dá para pular de até ~3 m antes da beirada.

**Vault** (o pulo vira vault quando uma coluna caída ou um degrau está a menos de `max(4; v) · 0,42 s` à frente, na linha do jogador):
- `v_y = √(2g · (topo + 0,4 − y_pés))`.
- A colisão com a fileira inteira de obstáculos baixos é ignorada até ela ficar para trás. Assim o vault nunca "engancha", nem quando o jogador troca de faixa no ar, e o momento é mantido com +1,5 m/s.
- Câmera: afundada (mola, 2,5), FOV +4, inclinação de 4° e poeira na mão que apoia.
- No PILGRIM o vault e o pulo dos buracos são automáticos.

### Slide

Não há mais obstáculo para passar por baixo: o slide é uma ferramenta de velocidade.
- `v(t) = v_base + B·e^(−k·t)`, com `B = 7 m/s` e `k = 2,2 s⁻¹`.
- Dura até 1,0 s, ou até soltar a tecla. Só começa com um novo aperto e 0,25 s de recarga.
- Pressionar no ar é queda rápida mantendo o momento.

### FOV dinâmico

```
FOV = FOV_config + clamp(0,9 · (v − v_base), −6, +10) − 7 · d + kicks
```

- `d` é o perigo (ver abaixo). Com o anjo perto, a visão afunila.
- Kicks: slide +6, vault +4, aterrissagem +10, tropeço −8. Todos decaem com `e^(−6t)`.

### Balanço da passada (headbob)

```
f = v / 5,2 m            (passos por segundo)
φ += π · f · dt
y    = 0,055 · (2·|sin φ| − 1)   (mais baixo quando o pé toca o chão)
x    = 0,030 · cos φ
roll = 0,7° · cos φ
```

- Um passo é contado quando `φ` cruza um múltiplo de π: toca o som de passo.
- Trocar de faixa inclina a câmera em `−(v_lateral / 8,5) · 3,5°`.

### Tremor de câmera (trauma)

Usa o sistema que já existe: `shake = trauma²`, ângulo de `4° · shake · ruído Perlin`, deslocamento de `0,12 m · shake`. O trauma decai 1,6 por segundo.

| Fonte | Trauma |
|---|---|
| Coluna tombando / chão subindo | `0,4 / 0,3 · (1 − distância / 45 m)` |
| Tropeço | 0,5 |
| Aterrissagem da entrada | 0,55 |
| Pouso do anjo | 0,6 |
| Anjo perto (contínuo) | `0,12 · d` |
| Captura | 1 |

### Tropeço, buraco, vida e rubber band

**Ao bater num obstáculo:**
- O obstáculo se quebra (o buraco não: ele só marca a batida).
- A velocidade cai para ×0,42 e volta a ×1 em 1,15 s (smoothstep).
- Vinheta vermelha, tremor de 0,5, FOV −8, hitstop de 0,05 s e zumbido no ouvido.
- Dano: `55 × multiplicador de dano da dificuldade`, via `PlayerHealth`. A barra de vida do HUD vira o contador de erros.
- A vida regenera 12/s (× cura da dificuldade) depois de 3 s sem bater.

**Caiu no buraco:** conta como uma batida e o jogador é jogado de volta para cima (11 m/s) sem parar de correr. Se ainda estiver em cima do buraco quando descer, é jogado de novo (sem novo dano). Rede de segurança: abaixo de y = −6 m, o jogador volta numa faixa inteira, 3 m à frente.

**Sem morte instantânea:**
- O obstáculo nunca mata direto: depois de uma pancada sobra pelo menos 1 de vida.
- O jogador só fica **condenado** (o anjo dá o bote) se a pancada mataria **e** ele já estava ferido. Com a vida cheia, a pancada nunca condena, nem na dificuldade WRATH.
- Na prática, morrer exige 2 erros perto um do outro. No PENITENT, a segunda pancada condena se vier em até ≈ 3,8 s depois da primeira.
- Em god mode o jogador nunca é condenado.

***Near miss*:** passar raspando por um obstáculo ativo (menos de 0,55 m de lado, ou 0,15 m por cima) toca um *whoosh*, dá FOV +3 e mostra **CLOSE CALL**.

**Perigo:**
- `d = clamp01(1,15 · (1 − vida/vida_máx) + pulso)`.
- O pulso sobe 0,35 a cada pancada e decai 0,45/s.

**Distância-alvo do anjo:**
- `G(d) = lerp(11 m, 4,5 m, d) × escala`. Escala por dificuldade: 1,2 / 1 / 0,9 / 0,8.
- A pressão vem dele, não dos obstáculos: mesmo sem errar, ele fica a 11 m, grande, brilhando em vermelho, com o caminho caindo logo atrás.

**Velocidade do anjo (controlador proporcional):**
- `v_anjo = v_base + K · (gap − G)`, com `K = 1,4 s⁻¹ × velocidade da dificuldade`.
- Limitada a `[0,5 ; 1,75] · v_base`, com aceleração máxima de 28 m/s².
- Freio: `v_anjo ≤ v_jogador + √(2 · 28 · (gap − G))`, então ele nunca passa do ponto depois de um tropeço.
- Piso de segurança: enquanto o jogador não está condenado nem preso, o anjo nunca chega a menos de `1,8 + 0,6 m`.

**Rasante pelos lados (sempre à vista):**
- A cada ~8 s (mais vezes com o perigo alto), o anjo grita e sai da perseguição por 2,4 s: abre para o lado oposto ao do jogador (±7 m) e passa 5 m **à frente** dele, inclinado, voltando para trás em seguida. Com `s = sin(π·t)`: lado `s`, frente `s²`, altura `+1,4·s`.
- A posição lógica dele (a que conta para o rubber band e para o desmoronamento) continua atrás. É só o corpo que passa ao lado.
- Desligado nos últimos 70 m antes do templo, quando ele pode pegar o jogador e fora da perseguição.

**Preso:**
- Velocidade para a frente abaixo de 3 m/s por 1,2 s faz `G` virar 0, e o anjo alcança.
- Captura só quando o jogador está condenado ou preso, e `gap < 1,8 m`. O anjo golpeia e o jogador morre.
- Na tela de morte, **R** volta ao último selo.

### Aviso (telegraph)

O tempo conta a partir de quando o jogador chegaria (`ttr = (z_obstáculo − z_frente_do_jogador) / v`):

| Tier | Começa a avisar (`T_aviso`) | Já pronto (`T_pronto`) | A 15 m/s |
|---|---|---|---|
| 1 | 4,2 s | 2,2 s | avisa a 63 m, pronto a 33 m |
| 2 | 4,0 s | 2,05 s | 60 m / 31 m |
| 3 | 3,8 s | 1,9 s | 57 m / 29 m |
| 4 | 3,6 s | 1,8 s | 54 m / 27 m |
| 5 | 3,4 s | 1,7 s | 51 m / 26 m |

- Escala por dificuldade: ×1,12 / 1 / 0,95 / 0,9.
- O aviso dura `T_aviso − T_pronto − T_surgir` (no mínimo 0,3 s). `T_surgir`: coluna tombando 0,82 s, buraco 0,2 s, chão subindo 0,4 s, coluna subindo 0,45 s.
- Se o jogador ganha tempo (dash), o obstáculo acontece mais cedo, ainda a tempo de ficar pronto.
- Se já é tarde demais para ficar pronto a tempo (checkpoint, dash longo), ele não aparece: nada nasce na cara do jogador.

**O aviso combina quatro sinais:**
- No ponto exato: a coluna balança cada vez mais para dentro do caminho (até 3,2°) com poeira caindo do topo, e uma faixa dourada no chão mostra onde ela vai cair; a laje do buraco treme e as juntas dela pulsam; a rachadura do chão que vai subir cresce.
- As juntas do caminho em volta pulsam em dourado.
- Um ronco de pedra toca no ponto (som 3D).
- O anjo ergue a mão (pose Cast) e um risco de luz voa da mão dele até o obstáculo: fica claro quem invocou.

---

## 3. Padrões de obstáculos

Cada módulo tem 24 m e 3 faixas de 2,4 m (E, C, D), em x = −2,4, 0 e +2,4. **Uma fileira por módulo**, em z = 14 m (o segmento de laje de 12 a 16 m): 24 m entre fileiras, ~1,5 s a 16 m/s. A dificuldade sobe pela combinação, não pela densidade. Cada padrão sorteia o espelho entre esquerda e direita.

| Obstáculo | Como acontece | Ocupa | Como passar |
|---|---|---|---|
| ╱ Coluna quebrada (3 m) | de pé na beira, balança e tomba para dentro | 1 faixa, deitada a 1,05 m | trocar de faixa ou pular (vault) |
| ━ Coluna inteira (5,4 m) | idem | 2 faixas, deitada a 1,18 m | trocar de faixa ou pular (vault) |
| ▢ Buraco | a laje racha, treme e cai na fenda | 1 faixa × 4 m | pular ou trocar de faixa |
| ▄ Chão subindo | a laje sobe como um degrau | 1 faixa × 2 m, 1 m de altura | pular (vault) ou trocar de faixa |
| █ Coluna subindo | sai da fenda através do caminho | 1 faixa, 2,9 m | trocar de faixa |

### T1 · Ensinar (um de cada, em ordem)

| Módulo | E | C | D | Leitura |
|---|---|---|---|---|
| 1º T1 | ╱ | | | trocar de faixa (ou vault) |
| 2º T1 | ▄ | ▄ | ▄ | o chão todo sobe: pular |
| 3º T1 | ▢ em faixa sorteada | | | pular ou desviar |
| 4º T1 | | █ | | desviar |

### T2 · Pares

| Variação | E | C | D | Leitura |
|---|---|---|---|---|
| a | ━ | ━ | | vault em E/C ou ir para D |
| b | █ | █ | | ir para D |
| c | | ▢ | ╱ | E livre, ou pular |
| d | ▄ | ▄ | ▄ | pular |
| e | ▢ | | ▢ | C livre, ou pular |

### T3 · Trios (três faixas ocupadas, uma passa pulando)

| Variação | E | C | D | Leitura |
|---|---|---|---|---|
| a | ━ | ━ | ▢ | vault em E/C ou pular em D |
| b | █ | ▄ | █ | pular no centro |
| c | ▢ | ▢ | █ | pular em E ou C |
| d | ╱ | ▢ | ╱ | pular em qualquer faixa |

### T4 · Fechado

| Variação | E | C | D | Leitura |
|---|---|---|---|---|
| a | ━ | ━ | █ | vault em E ou C |
| b | ▢ | ▢ | ▢ | o caminho todo abre: pular |
| c | █ | █ | ▢ | pular em D |
| d | ▢ | ▄ | ▢ | pular em qualquer faixa |

### T5 · Juízo

| Variação | E | C | D | Leitura |
|---|---|---|---|---|
| a | ━ (z 14) | ━ / ╱ | ╱ (z 15,2) | duas colunas, uma de cada lado: vault em qualquer faixa |
| b | ▢ | ▢ | ▄ | pular |
| c | █ | ▢ | █ | só o centro, pulando |
| d | ▢ | ━ | ━ | vault em C/D ou pular em E |

O espelho troca E e D, inclusive o lado de onde a coluna tomba.

**Regras de justiça (checadas ao desenhar os padrões):**
- Toda fileira tem uma faixa livre, ou dá para passar pulando.
- Com 24 m entre fileiras e o aviso a ~55 m, o jogador sempre vê a fileira seguinte antes de chegar na atual: dá para trocar de faixa com calma.
- As colunas da colunata ficam em z = 2 e 10 m, longe da fileira: nada do cenário esconde um obstáculo.
- O pulo cobre 7–10 m e todo obstáculo de pular tem no máximo 4 m de comprimento.

### Roteiro (34 módulos = 816 m)

| Módulos | Conteúdo | Perigo novo (`ChunkPatterns.HazardTable`) |
|---|---|---|
| 0–1 | pouso, o anjo chega (sem obstáculos) | |
| 2–10 | T1, T1, T1, T2, T1, T2, T2, T3, T2 | selo de luz em 5 e 8 |
| 11 | **Selo 1** | |
| 12–19 | T3, T3, T4, T3, respiro, T4, T4, T3 | viga 12 e 19, laser baixo 13, selo de luz 15, laser alto 17, laser que varre (baixo) 18; meteoros de 12 a 30 |
| 20 | **Selo 2** | |
| 21–30 | T4, T5, T4, T5, T5, T4, T5, T5, T5, T5 | laser que varre (alto) 21 e 29, laser baixo 22 e 27, selo de luz 23 e 30, gravidade baixa 24 e 28 (sem fileira), **inversão** 26 (sem fileira) |
| 31–32 | Up is Down: a subida até o templo (sem obstáculos) | (continua invertido) |
| 33 | o templo | |

**Estilos dos módulos:**
- Caminho (6 variações do vale, sorteadas com a seed): lajes irregulares de mármore em 3 faixas, borda em degraus, colunata dos dois lados (algumas colunas partidas ou faltando, às vezes com arquitrave), areia, grama e ruínas: tocos, esferas, pedestais, tambores caídos e, ao longe, colunas gigantes de 22–52 m, algumas tortas ou com uma esfera no topo.
- Selo: portal de duas colunas de 10 m com lintel, braseiros de fogo branco e o selo gravado no chão.
- Aproximação (2 variações): rachaduras acesas, esferas e tambores flutuando.
- Templo: escadaria, seis colunas na frente, cela com a porta de luz (7,2 × 8,1 m), frontão.

### Perigos novos (a dificuldade)

Antes eram 7 respiros e só a fileira do chão; agora são 2 respiros e um perigo novo na maioria dos módulos. Todos em ouro pálido (o poder do anjo); o perigo do chão continua brasa. Cada um acorda pelo **tempo** até o jogador (como o aviso dos obstáculos) e mostra a dica do controle na primeira vez.

| Perigo | Script | Como passa | Valores |
|---|---|---|---|
| Selo de luz | `DestructibleBarrier` | atirar no orbe (qualquer arma) antes de chegar; bater na parede é tropeço | acorda 5,5 s antes; orbe a 3,1 m, colisor 1,05 m |
| Viga suspensa | `SweepingLaserHazard` (StoneBeam) | deslizar (CTRL) | de 1,2 a 2,0 m; a cápsula deslizando tem 0,9 m |
| Laser baixo | `SweepingLaserHazard` (LaserLow) | pular | 0,45 m |
| Laser alto | `SweepingLaserHazard` (LaserHigh) | deslizar, ou pular no tempo certo | 1,3 m |
| Laser que varre | `SweepingLaserHazard` (SweepLaser) | o mesmo, mas ele vem a 7 m/s | pisca 0,6 s antes de andar |
| Meteoros | `MeteorStrikeSpawner` | sair do anel dourado (1,4 s de aviso) ou estar no ar | intervalo 3,4 → 1,7 s; nunca a ±4,5 m de uma fileira |
| Gravidade baixa | `GravityFlipZone` (LowGravity) | passar pelo anel e pular o vão de 16 m; desviar das pedras no ar | gravidade ×0,32 por 2,6 s (pulo ≈ 28 m) |
| Inversão | `GravityFlipZone` (Invert) | atravessar o arco: a câmera gira 180° e A/D + mouse espelham | ilusão de câmera: a física não muda |

Uma batida em qualquer perigo novo é o mesmo tropeço dos obstáculos (`ChaseRunner.HitObstacle(null, …)`): perde velocidade e vida, nunca mata direto.

### Montagem e checklist (Inspector)

Os perigos são criados por código (pool do `ChunkSpawner`, filhos do módulo): **não há prefab para montar**.

- **Cena do Ato 3** (`Assets/_Wrath/Scenes/WRATH_Act3_RunForYourLife.unity`): rode **WRATH → Utilitários → Gerar Materiais do Ato 3** e depois **WRATH → Criar Ato 3**. Confira: `Spawn_Start` em (0; 0,05; LandingZ) com o Z para a frente; uma instância de `Player_Master` (armado); `Act3Director` com `player`, `angel` e `tuning`; `PostFX` global com `WRATH_Act3_PostFX`; a luz `Moon`.
- **Tiro nos orbes:** o orbe tem um `SphereCollider` (não trigger) na camada **Default**; as armas usam `Physics.DefaultRaycastLayers` e ignoram triggers. Não mude a camada do orbe nem coloque triggers na frente dele. O orbe ignora a cápsula do jogador (`Physics.IgnoreCollision`).
- **Lasers, vigas, pedras, meteoros:** sem colisor; a batida é analítica (caixa/esfera contra a cápsula do jogador).
- **Cena dos Atos 1-2** (`Level1_2.unity`, índice 0): o `GameDirector` com `Level12Flow`; o `Trigger_To_Level3` embaixo da arena; nada a configurar para o Ato 3 (o `LevelHandoff` acha a cena pelo nome).
- **Build Settings:** `Level1_2` (0), `WRATH_Act3_RunForYourLife` (já na lista). O Ato 4 entra com o nome `WRATH_Act4_UpIsDown`.
- **Camadas 30 e 31:** reservadas para a transição Espelho d'Água. Não use.


---

## 4. Iluminação, pós-processamento, névoa e som

**Noite:**
- Céu `WRATH/TempleNight`: estrelas, lua com halo atrás do jogador, faixas de névoa e o feixe do templo no horizonte à frente.
- Lua: luz direcional fria `(0,64; 0,71; 0,88)`, intensidade 0,75, sombras duras. Vem de trás do jogador, então as sombras das ruínas apontam para o templo.
- Ambiente Trilight azul-prateado: céu `(0,25; 0,27; 0,34)`, horizonte `(0,16; 0,17; 0,2)`, chão `(0,05; 0,05; 0,06)`.
- Luz divina (dourada): juntas das lajes se montando, pulsos de aviso, braseiros dos selos, porta do templo (luz pontual de alcance 34 m e raios de luz em cartões aditivos).

**Névoa:**
- Linear de 24 a 165 m, cor `(0,085; 0,095; 0,12)`. O horizonte do céu tem a mesma cor.
- Com o anjo perto, o fim da névoa cai para 80%: o mundo "fecha".
- Chegando no templo a névoa e o céu clareiam até o branco (`ExitBlend`); ao atravessar a porta, tudo vira luz (`Whiteout`).

**Pós-processamento** (perfil próprio, `Generated/WRATH_Act3_PostFX.asset`, reaplicado em runtime):
- Bloom: limiar 0,95, intensidade 1,35, espalhamento 0,72, tom quente.
- Tonemapping neutro. Exposição +0,15, contraste 14, saturação −42, filtro levemente frio.
- Vinheta azul-escura 0,34, mais `0,22·d` e o pulso do tropeço, puxando para o vermelho escuro com o anjo colado.
- Aberração cromática `0,04 + 0,4·d`. Distorção de lente na aterrissagem e na porta.

As opções de bloom, brilho e vinheta das Configurações continuam valendo.

**Queda de entrada (sóbria, sem neon):** fade do preto, três camadas de nuvem cinza, câmera olhando para baixo (78°) que vai levantando perto do chão (até 28°), vento, gravidade pela metade com queda máxima de 38 m/s. As nuvens somem em 2 s depois do pouso.

**Up is Down (últimos 50 m):**
- Esferas e tambores de coluna sobem devagar, girando. As rachaduras do chão brilham.
- A gravidade do jogador vai de 1 para 0,6, e a câmera balança.
- A névoa e o céu começam a clarear, e o som abre um *swell* invertido.
- Na porta: a câmera gira 180°, o FOV abre 14° e o olhar sobe. "Em cima vira embaixo".

**Som reativo à distância do anjo** (`proximidade = 1 − gap/25`):

| Elemento | Comportamento |
|---|---|
| Música (`music_industrial`) | Passa-baixa de 22 kHz até 900 Hz conforme `d^1,2`. Volume de 0,8 até 0,55. |
| Batimento cardíaco | 75 a 170 bpm, volume `smoothstep(0,1; 0,8; d)`. A vinheta pulsa junto. |
| Coro do anjo | Acorde em lá menor, 3D na posição do anjo, volume `proximidade²`. Bater de asas também 3D. |
| Caminho | Ronco 3D na linha de desmoronamento. |
| Obstáculos | Ronco 3D no aviso, pancada quando a coluna bate no chão, estalo de pedra no buraco e no chão subindo, estilhaço ao quebrar. |
| Movimento | Passos sincronizados com o balanço da câmera, atrito do slide, vento na queda e na porta. |
| Tropeço | Pancada mais zumbido de 3,1 kHz. |

Volumes: música × `musicVolume`, efeitos × `sfxVolume` das Configurações. O volume geral fica no `AudioListener`.

---

## 5. Código

Tudo em `Assets/_Wrath/Scripts/Act3/`, no namespace `Wrath.Act3`, com comentários em português como no resto do projeto.

**Por onde começar a ler:**
- `ChunkSpawner.Tick`: spawn à frente, frente de montagem, desmoronamento e reciclagem.
- `PathChunk.Tick` e `PathTile.Tick`: a animação das peças.
- `ObstacleTelegraphSystem.Update`: quando cada obstáculo avisa e acontece.
- `ChaseRunner.Update` e `HitObstacle`: curva de velocidade, tropeço, buraco, rubber band.
- `BossPursuitAI.TickChase` e `TickFlank`: o controlador do anjo e o rasante.
- `Act3Director.Update`: a linha de desmoronamento, os selos e o templo.

**Afinar:** tudo em `ChaseTuning`, no Inspector do objeto `Act3Director` da cena.

**Trocar a arte por modelos da equipe:**
- `ObstacleKit.Build` devolve um GameObject com `SummonedObstacle`. Troque a malha do filho `Body` (nas colunas, o filho `Mesh` do pivô) mantendo a caixa de colisão (`hitCenter`/`hitSize`).
- Os módulos vêm de `TempleKit.BuildChunk(estilo, variação)`. Cada peça que se monta é um `PathTile`; o que não deve se montar (o vale, a areia) fica fora deles.
