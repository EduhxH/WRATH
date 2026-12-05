# Air Combo da Espada do Éden

Juggle aéreo do combate corpo a corpo, inspirado em *Devil May Cry* (High Time, Helm Breaker) e na arquitetura aérea do [FlowSlayer](https://github.com/Andreas-Chatti/FlowSlayer). Faz parte do **combate base**: vale nos Atos 1 e 2 e em qualquer cena futura, e fica **desligado** no Ato 3 (*Run for Your Life*), no Ato 4 (*Up is Down*) e no epílogo.

**Estado:** o código compila (runtime e editor), mas **ainda não foi testado no Play Mode**. Os números abaixo são um primeiro chute, calculados para os corpos do jogo (gravidade 42 do jogador, 30 do Husk, alcance da espada 3,4 m).

---

## Como se joga

| Golpe | Teclado / mouse | Gamepad | O que faz |
|---|---|---|---|
| **Lançador** | S + botão esquerdo, no chão (ou botão esquerdo durante o slide) | analógico para trás + RT (ou RT no slide) | Corte de baixo para cima que joga o inimigo ~4,8 m para cima |
| **Subir junto** (High Time) | segurar o botão esquerdo no lançador | segurar RT | O jogador pula atrás do inimigo e chega no topo junto com ele |
| **Combo aéreo** | botão esquerdo no ar | RT | Os 3 golpes normais da espada; cada golpe segura os dois no ar |
| **Aerial Slam** (Helm Breaker) | Ctrl / C no ar perto do inimigo, ou botão esquerdo mirando para baixo | B, ou RT mirando para baixo | Corte para baixo que crava o inimigo no chão, com onda de choque |

Tiros também seguram um inimigo no ar (pop pequeno); o foguete dá um pop maior.

## Os quatro pilares

```
 lançador ──► Rising ──(velocity.y ≤ 0)──► Apex (0,32 s, gravidade ×0,03)
                                              │
                         golpe aéreo ◄────────┤  cada golpe: pop de 0,4 m (×0,8 por golpe),
                              │               │  janela de 0,45 s com gravidade ×0,2
                              ▼               ▼
                          Floating ──(janela acabou ou 4 golpes)──► Falling ──► chão (Recover)
                              │
             slam / ataque para baixo
                              ▼
                           Spiked (70 m/s) ──► chão: dano + onda de choque (Stagger: dano ×2)
```

**A. Lançador.** O inimigo sai do chão a 17 m/s. Um toque rápido deixa o jogador no chão; segurando o ataque por 0,12 s depois do acerto, o jogador pula com a velocidade exata para os pés dele pararem 0,4 m abaixo dos pés do inimigo no topo, e a velocidade horizontal é ajustada para chegar a 2,2 m dele. Com os valores padrão os dois chegam ao topo com ~10 ms de diferença.

**B. Ápice.** O `JuggleBody` vigia a `velocity.y` do inimigo. Quando ela chega a zero depois do lançamento, ele congela por 0,32 s com gravidade ×0,03. O jogador que subiu junto ganha o mesmo congelamento no topo dele.

**C. Juggle.** Cada golpe da espada num inimigo no ar:
- reinicia uma janela de 0,45 s com gravidade ×0,2, no inimigo e no jogador (se o jogador também estiver no ar);
- dá um pop de 0,4 m nos dois. A altura vira velocidade pela gravidade de cada corpo, então os dois sobem igual. Cada golpe seguido sobe ×0,8 do anterior;
- puxa a velocidade horizontal do jogador para a do inimigo (85%) e mantém o jogador a ~2,2 m dele enquanto flutua (segurar S desliga esse ímã);
- dá 0,06 s de hitstop global e 0,08 s de câmera lenta local no inimigo, que "pesa" na lâmina (a ideia de dilatação local do FlowSlayer).

Depois de **4 golpes de sustentação** os golpes só dão dano e os dois caem. O limite volta quando o jogador toca o chão (trocar de arma no ar não devolve). Um golpe dado ainda na subida do lançador não gasta o limite.

**D. Aerial Slam.** Começa quando um slam (Ctrl/C) ou um ataque mirando para baixo (mira ≥ 33° abaixo do horizonte) acontece com um inimigo no ar a até 4,5 m na horizontal (de 6 m abaixo a 3 m acima dos pés do jogador). O corte dá 30 de dano e crava o inimigo a 70 m/s. Ao tocar o chão ele toma mais 35, solta uma onda de choque de 20 de dano em 4 m e fica atordoado (o Husk em *Stagger* toma dano em dobro). O slam do próprio jogador ainda dá a onda de choque normal dele ao aterrissar. Sem inimigo no ar por perto, o slam é o de sempre.

**E. Estilo.** `LAUNCHER` (60), `AIR JUGGLE` (30 por golpe aéreo; o feed junta em "AIR JUGGLE ×N") e `AERIAL SLAM` (120, ao aterrissar). Vão pelo `GameEvents.RaiseStyle`, o mesmo canal do `WEAK POINT` e do `SHATTERED`. Mortes no ar continuam dando `ASCENDED`, e mortes pelo impacto dão `FALL FROM GRACE` (dano do tipo `Slam`).

## Quem é imune

- **O anjo (*The First Fallen*)** e qualquer chefe: não têm `JuggleBody` (e `isBoss` bloqueia de qualquer jeito). Golpes no ar contra ele dão só o dano e o hitstop normais da espada, e o jogador não flutua.
- **Inimigos pesados:** desligue `launchable` no `JuggleBody` deles (ou baixe `launchScale` para subirem menos).
- Cristais, estátuas e o que não for `EnemyHealth` com `CharacterController` ficam de fora.
- O Husk não pode ser lançado enquanto sai do chão.

## Onde fica desligado

O `AerialCombat.Allowed` só deixa o Air Combo valer com **a Espada na mão** e:
- fora das cenas cujo nome começa com `WRATH_Act3`, `WRATH_Act4`, `WRATH_Epilogue` ou `Level3_` (campo `disabledScenePrefixes`);
- com `PlayerMotor.ExternalControl` e `autoRun` desligados (Ato 4 agarrado / buraco negro; perseguição do Ato 3);
- com a espada não pilotada de fora (`SwordOfEden.ExternallyDriven`, Ato 4);
- com `WrathInput.CombatEnabled` ligado.

Fora disso a espada faz exatamente o que fazia antes. Nenhum arquivo do Ato 3 ou do Ato 4 foi alterado.

## Arquitetura

| Arquivo | Papel |
|---|---|
| `Scripts/Player/AerialCombat.cs` | Regras do lado do jogador: lançador, subir junto, ápice e flutuação do jogador, ímã de distância, Aerial Slam, estilo. Guarda **todos os números** em `AirComboTuning` (Inspector). O `WrathPlayer` adiciona o componente sozinho se o `Player_Master` não tiver. |
| `Scripts/Combat/JuggleBody.cs` | Corpo do inimigo no ar: fases Rising → Apex → Floating → Falling, Spiked e o impacto. Enquanto está no ar, ele move o `CharacterController` do inimigo. Aqui ficam só o peso (`launchable`, `launchScale`), a gravidade e o freio no ar. Os tiros seguram o inimigo pelo evento `EnemyHealth.Damaged`. |
| `Scripts/Weapons/SwordOfEden.cs` | Dois golpes novos (estados `Launcher` e `AirSlam`, com arcos de animação próprios). Avisa o `AerialCombat` a cada acerto (`OnSwordHit`, com um `attackId` por golpe). |
| `Scripts/Player/PlayerMotor.cs` | `ComboGravityScale` (separado do `GravityScale`, que é das zonas do Ato 3), evento `SlamStarted` e `TrySlam()`. |
| `Scripts/Enemies/HuskEnemy.cs` | Adiciona o `JuggleBody`; no ar não anda nem ataca (e não pode ser aparado); ao cair entra em `Recover`, ou em `Stagger` se veio cravado. Pose de "arremessado". Campo `trainingDummy` para testes. |
| `Editor/AirComboTestMenu.cs` | Menu **WRATH → Testes** para criar Husks no Play Mode. |
| `Editor/WrathArenaBuilder.cs` | O `Player_Master` gerado já vem com o `AerialCombat`. |

**Por que assim:** a espada já é dona da máquina de golpes, e o motor é dona da física do jogador, então os dois só ganharam ganchos pequenos. A regra do combo mora num lugar só (`AerialCombat`), e o corpo de cada inimigo mora nele (`JuggleBody`). Um arquétipo novo vira lançável com um `AddComponent<JuggleBody>()` e algumas linhas no `Update` dele: não mover quando `IsAirborne`. Diferenças em relação ao FlowSlayer (Unreal): lá a suspensão é disparada pelo golpe via `MOVE_Flying` e não existe detecção de ápice no código. Aqui o ápice é detectado (`velocity.y ≤ 0`) e a gravidade é escalada, como pedido.

**Domain Reload desligado:** o único estado estático novo é `JuggleBody.All`, limpo num `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]`. `AirComboTuning.Default` é só leitura.

## Sons

Por enquanto o Air Combo usa sons que já existem (sem mexer na tabela `Mix` do `Sfx`):
- lançador: `weapons/sword_swing_03` grave, e `weapons/sword_thrust_release` agudo ao conectar;
- Husk lançado: `enemies/husk_growl` agudo;
- Aerial Slam: `weapons/sword_swing_03` mais grave, e `weapons/sword_hit_flesh` grave no corte;
- impacto no chão: `player/slam_impact` 3D na posição do inimigo.

Sons dedicados combinariam mais: um *whoosh* de lançador, um corte descendente e um impacto de carne na pedra.

---

## Checklist de testes no Ato 2

**Preparar**
1. Abra `Assets/Level1_2_Core/Scenes/Level1_2.unity` (ou **WRATH → Jogar**).
2. No objeto `GameDirector`, marque **Start In Arena** no `Level12Flow`: o jogo começa na arena, armado.
3. Dê Play. Com a espada na mão (tecla 1), use **WRATH → Testes → Spawnar Husk de treino, 400 HP e parado**. Ele aparece 6 m à frente e não ataca. Para a sensação de combate de verdade, use **Spawnar Husk** (55 HP, ataca).
4. Para mexer nos números: selecione o objeto `Player_Master` na Hierarchy e abra **Aerial Combat → Tuning** no Inspector. As mudanças no Play Mode somem ao sair. Para guardar: no Play Mode, ⋮ → **Copy Component**; fora dele, abra `Assets/Shared/Prefabs/Player_Master.prefab`, adicione o componente **Aerial Combat** se ainda não tiver (o prefab atual não tem: o jogo o adiciona em runtime) e use ⋮ → **Paste Component Values**. Regerar o prefab pelo menu **WRATH → Gerar Player_Master** também adiciona o componente, mas apaga edições feitas à mão no prefab.
5. O anjo continua atacando. Se atrapalhar, teste no lobby do Ato 1 (desmarque *Start In Arena*, pegue a espada no altar e spawne o Husk lá).

**Lançador (A)**
- [ ] S + clique perto do Husk: o golpe sobe de baixo para cima, o Husk sobe ~4,8 m quase reto, aparece "LAUNCHER" no estilo e um hitstop curto.
- [ ] Clique rápido: o jogador fica no chão. Segurando o clique: o jogador sobe e para no topo junto com o Husk, a ~2 m dele, com ele na altura da mira.
- [ ] Clique durante o slide também lança.
- [ ] S + clique sem inimigo: o golpe sai e nada sobe.
- [ ] Andando para trás atirando com a espada, o lançador não atrapalha demais. Se atrapalhar, aumente `backInputThreshold` ou desligue `launcherOnBackAttack` e fique só com o slide.

**Ápice (B)**
- [ ] O Husk para no topo por ~1/3 de segundo, com os braços se debatendo.
- [ ] Sem golpes, ele cai com a gravidade normal e se levanta (Recover) em ~0,6 s.

**Juggle (C)**
- [ ] No topo, 3-4 cliques mantêm os dois flutuando, subindo um pouco a cada golpe; "AIR JUGGLE ×N" no estilo.
- [ ] O 5º golpe dá dano, mas os dois começam a cair.
- [ ] O jogador não se afasta do Husk durante o combo; segurar S solta o ímã.
- [ ] Pulo normal + golpe num Husk lançado também segura o jogador no ar.
- [ ] Shotgun/nailgun num Husk no ar o seguram um pouco; o foguete dá um pop maior; nenhum dos dois deixa ele no ar para sempre.
- [ ] O dash no ar sai da flutuação sem um "congelamento" estranho depois.
- [ ] Do chão, golpes num Husk caindo também o seguram, mas só até o limite.

**Aerial Slam (D)**
- [ ] Ctrl no ar perto do Husk: a lâmina corta para baixo, o Husk desce em linha reta, poeira e tremor no impacto; "AERIAL SLAM" ao aterrissar.
- [ ] Clique mirando bem para baixo no ar também dispara o Aerial Slam; mirando reto, é um golpe normal.
- [ ] Outro Husk perto do ponto de impacto toma a onda de choque.
- [ ] O Husk cravado fica atordoado (cabeça baixa) e toma dano em dobro por ~1,2 s.
- [ ] Ctrl no ar longe de qualquer inimigo lançado: slam normal, sem animação nova.

**Restrições (E)**
- [ ] Pular e golpear o anjo no ar: só dano e hitstop; o anjo não sobe e o jogador não flutua.
- [ ] Com shotgun/nailgun/foguete na mão: S + clique atira normal; Ctrl no ar é o slam normal.
- [ ] **WRATH → Jogar Ato 3**: espada e slide se comportam como antes (sem lançador).
- [ ] **WRATH → Jogar Ato 4**: a espada do Colosso funciona como antes.
- [ ] Sair e entrar no Play Mode várias vezes (Domain Reload desligado): sem erros de referência nula.

**O que ajustar para o *game feel***

| Sensação | Campo (`AirComboTuning`) |
|---|---|
| Sobe pouco / demais | `launchVelocityY` (altura = v² / 60 no Husk) |
| Topo curto demais para começar o combo | `apexFreezeTime` (0,25 – 0,40) |
| Combo flutua demais / cai rápido | `aerialGravityScale` (0,15 – 0,25), `juggleWindow` |
| Cada golpe sobe demais | `aerialPopHeight`, `popFalloff` |
| Combo longo / curto demais | `maxSustainedHits` |
| Golpes sem peso | `aerialHitstop`, `victimHitFreeze`, `victimHitFreezeScale` |
| Inimigo foge do alcance | `aerialPush`, `comboDistance`, `airAssistAccel` |
| Subir junto dispara sem querer / difícil | `followHoldTime` |
| Aerial Slam difícil de acertar | `helmBreakerReach`, `downAttackAim` |
| Husk morre antes de fazer o combo | o Husk tem 55 HP: `launcherDamage` mais baixo, ou o Husk de treino |

## Pontos em aberto

- Nada foi testado no Play Mode.
- O Husk comum (55 HP) morre em 2-3 golpes da espada, então um combo aéreo completo só cabe em inimigos mais resistentes. Decidir se os golpes aéreos devem dar menos dano (estilo DMC) ou se os próximos arquétipos já nascem mais resistentes.
- O painel de habilidades do Ato 1 (`SwordTutorial`) ainda não mostra o lançador e o Aerial Slam.
- No Ato 2 de verdade não há Husks (o anjo só os invoca na fase 2, desligada no Ato 2). Na luta atual o Air Combo só aparece com inimigos spawnados.
