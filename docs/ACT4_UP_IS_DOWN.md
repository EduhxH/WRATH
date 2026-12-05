# Ato 4 — Up is Down (e o epílogo no vale)

O combate final, a **tinta e papel**: tudo a preto e branco puro (branco de papel, preto de tinta, tracejado, contornos grossos, nenhuma cor saturada). No centro do abismo ergue-se o **Serafim Colosso**, uma catedral gótica invertida e viva: armadura de mármore partido, nervuras arquitetónicas expostas, mantos de tinta rasgados, anéis a flutuar nas juntas, máscara de estátua com coroa de monólitos negros e auréola dupla, 6 asas de lâminas brancas e penas de tinta líquida, pó de giz e tinta sempre a cair. O braço direito tem placas brancas lisas (não se agarram) e, no dorso do antebraço, um **caminho contínuo de pelo negro** que se agarra com Shift.

O jogador sobe uma espiral de lajes brancas à volta do Colosso enquanto ele varre e esmaga, aguenta o corredor virado ao contrário, sobe pelo pelo do braço, é erguido até ao rosto e, num **ESPAÇO** em câmara lenta, salta e crava a Espada do Éden na testa. Depois martela o botão direito até ela entrar toda. Nasce um **buraco negro**; acordas num **vale ao entardecer** (estilo PS2) enquanto sobem os créditos.

**Só se morre ao cair no abismo**: sem barra de vida, sem barra do chefe, volta rápida ao checkpoint. É uma demo de 5 minutos: o Ato 4 deve durar 2 a 3 e é permissivo.

**Estado (2026-12-05):** o código compila (cópias dos `.csproj` do Unity com `dotnet build`, 0 erros) e os shaders compilam no FXC (o `D3DCompiler_47` do Unity). **Ainda ninguém o jogou no editor**: os números foram calculados no papel e falta afinar (ver [Afinar no Unity](#4-afinar-no-unity)).

---

## Como testar

1. No Unity, menu **WRATH > Criar Ato 4 (Up is Down)**: cria (ou recria) `Assets/_Wrath/Scenes/WRATH_Act4_UpIsDown.unity` e o epílogo se faltar, e põe-nos nas Build Settings. A cena que está no repositório já serve.
2. **WRATH > Jogar Ato 4** abre a cena e carrega em Play.
3. No `Act4Director` da cena:
   - **Skip Intro**: começa já de pé na laje de partida, sem a queda de entrada.
   - **Debug Start**: `C0_Start`, `C1`, `C2_BeforeCorridor`, `C3_AfterCorridor`, `C4_Top` (a mão já pousada), `C5_RaisedArm` (no braço erguido, o QTE), `Impale` (a espada já cravada) ou `Ending` (direto ao buraco negro).
4. **WRATH > Jogar Epílogo** joga o vale sozinho. No `ValleyBuilder`, botão direito > **Construir prévia** mostra o vale no editor.

**Controlos do Ato 4:**

| Ação | Teclado e rato | Comando |
|---|---|---|
| Andar / olhar | WASD / rato | analógicos |
| Saltar; agarrado: impulso (Espaço + direção) ou largar (Espaço sozinho); **ESPAÇO** no QTE | Espaço | A |
| Agarrar o pelo negro e continuar agarrado (segurar); no chão sem pelo perto: deslizar; segurar no corredor e no braço virado | Shift | RB |
| Cravar a espada (martelar) | botão direito | LT |
| Voltar ao último checkpoint (na pausa: recarrega a cena lá) | R | Select |
| Pausa | Esc | Start |

Muros baixos sobem-se sozinhos a correr (vault) e bordas até 2,1 m também (mantle), mesmo no ar. Não há dash nem parry.

---

## Fluxo do nível

1. **Queda de entrada** até à laje de partida (C0), a olhar para baixo para a espiral e para o Colosso adormecido. Ao aterrar arma-se a morte por queda; 1,2 s depois o Colosso **desperta** (cabeça sobe, asas abrem, olhos acendem). Começa `music_epic`.
2. **Fase 1, a espiral** (18 peças num círculo de 22 m, a subir 24 m em ~1,3 voltas): lajes, muros baixos (vault), escadas, rampa, um arco baixo (só passa a deslizar) e checkpoints C1 e C2. Acima de 3 m de altura o Colosso ataca a cada 4,5–7 s com a mão do lado do jogador:
   - **Varrimento:** a mão desce à frente do jogador e varre a laje rente ao chão, na direção dele: **salta por cima** (o HUD grita *JUMP!*). Junto a muros a mão passa mais alta: desliza por baixo.
   - **Golpe:** uma sombra de tinta segue o jogador 1,1 s, trava e a mão cai espalmada: **sai da sombra** (*MOVE!*).
   - Quem é atingido voa para fora da espiral (e cai). Sem golpes no setor de trás (θ 235°–305°, os braços não chegam), no corredor, no muro de pelo, no topo e 3 s depois de um respawn.
3. **Fase 2, o corredor** (meio da espiral): ao chegar ao terço do meio, os portões descem, aparece **HOLD SHIFT!** e a mão esquerda agarra o encaixe do telhado, levanta o corredor, abana, **vira-o 180°** (a câmara roda com ele), abana outra vez, completa a volta e pousa-o. Segurar Shift = preso ao chão do corredor. Largar com ele no ar (0,35 s de tolerância) = cai. Depois vem C3.
4. **Muro de pelo** (5 m): aprende-se a agarrar (Shift) e a subir (WASD); no topo sobe-se para a laje sozinho.
5. **Fase 3, o braço:** no topo (C4) o Colosso deita a mão direita na laje (dedos para o jogador, dorso para cima). Sobe-se para a mão e agarra-se o pelo do antebraço (que sobe para fora, por cima do abismo). A 40% do pelo (ou 7 s agarrado) ele avisa (*HOLD SHIFT!*), **vira o braço ao contrário** e abana: largar = morte. Depois ergue o braço até à frente do rosto, com o jogador preso (daqui o checkpoint é **C5**, no braço erguido).
6. **QTE:** ele olha para o jogador, o tempo cai para 20%, a câmara foca a testa e aparece **SPACE** num anel que encolhe (1,6 s reais). Falhar: ele sacode o braço e atira o jogador (volta ao C5 e tenta outra vez). Acertar: salto em câmara lenta (Motion Warping até à testa) com a espada erguida.
7. **Fase 4, cravar:** a espada entra na testa; martelar o botão direito enche a barra (*MASH RMB*, ~12–15 cliques), que desce devagar e leva trancos quando a cabeça se debate. Barra cheia = o Colosso morre.
8. **Buraco negro → epílogo.**

### O fim: buraco negro

| Fase | Tempo (real) | O que acontece |
|---|---|---|
| A | 1,8 s | Câmara lenta (20%), o corpo treme e debate-se, os olhos estouram de branco, o jogador solta a espada e flutua. |
| B | 2,2 s | Implosão: as peças do corpo soltam-se a girar, o peito vira uma esfera preta com um anel de luz branca e lente gravitacional, jatos de tinta. O jogador é atirado 18 m para trás. |
| C | 5,5 s | Tudo (lajes, corredor, cenário, peças) é sugado em espiral; o jogador entra em espiral, o FOV estica, a câmara rola, o som fecha num passa-baixo com distorção até ao silêncio. |
| D | ~3 s | Clarão branco, preto e silêncio; ativa o epílogo (já carregado em segundo plano). |

### O epílogo (estilo PS2)

Ecrã preto, o som do vale sobe (água, brisa, pássaros) e os olhos abrem-se: o jogador está deitado na relva entre o trilho e o riacho, a olhar o céu pela copa de uma árvore grande. Levanta-se e fica livre (sem armas, sem HUD, sem música) enquanto os créditos sobem até **THANK YOU FOR PLAYING**; depois, Esc volta ao título.

O vale (a única parte a cores) tem o visual de uma consola PS2 (referência: o gist de shaders PS2 do gsimone):
- **Pontilhado Bayer 4×4 + quantização de 5 bits por canal**, como o framebuffer de 16 bits do PS2: `Shaders/PS2Dither.hlsl` (`PS2Quantize`), chamado no fim do fragmento de `ValleyTerrain`, `ValleyFoliage`, `ValleyProp`, `StreamWater`, `ValleySky` e `ValleyShaft`. A quantização faz-se em sRGB (o projeto está em espaço linear), sem passe de render extra.
- **Ambiente em harmónicos esféricos** (L0+L1+L2) no lugar do degradê de hemisfério: o `ValleyBuilder.UploadAmbientSH` monta um `SphericalHarmonicsL2` (céu em cima e chão em baixo exatos + um brilho dourado do lado do sol, `ambientSunGlow`) e sobe os 7 vetores `_ValleySHAr.._ValleySHC` no formato de `unity_SHAr..unity_SHC`; o `ValleyAmbient(n)` do `ValleyCommon.hlsl` avalia-os com a conta do ShadeSH9 (sem eles, volta ao hemisfério antigo).
- **Raios de sol entre as árvores:** cartões aditivos (`Shaders/ValleyShaft.shader`, material `Resources/Epilogue/Epilogue_Shafts.mat`) que nascem dentro das copas perto do caminho e seguem a luz do sol baixo, virados para a câmara à volta do próprio eixo, a apagar de perto, de ponta e na névoa (`ValleyBuilder.BuildShafts`: `sunShafts`, `shaftCount`, `shaftMaxDistance`).
- Já existiam: sol dourado com sombras, névoa, *lens flare* (`Epilogue/RetroLensFlare.cs`), texturas pequenas com filtro *Point*.

---

## 1. Arquitetura

Tudo é montado em runtime pelo `Act4Director` (a cena só tem o jogador, o `AbyssAtmosphere`, o Volume e o diretor). Comentários do código em português do Brasil; textos do jogo em inglês. Pastas: `Assets/_Wrath/Scripts/Act4`, `Shaders`, `Resources/Act4`.

| Componente | O que faz |
|---|---|
| `Act4Director` | Monta e liga tudo, entrada, `DebugStart`, GodMode, esconde os painéis do HUD, **grade de tinta** em runtime (Volume global: saturação −100, contraste +22), dicas, pausa/recomeço (`IGameFlow`). R = voltar ao checkpoint. |
| `Act4Tuning` | Todos os números (versão 4). Subir `Version` repõe os valores nas cenas salvas. |
| `ManifoldProceduralWorld` | A espiral de 18 peças (raio 22 m, θ a partir de 95° e a diminuir), o corredor (`CorridorRig`), o cenário distante e a sucção do fim. Matemática do caminho: `ThetaToS`, `SToTheta`, `HeightAtTheta`, `Locate`, `PathTangent`, `Radial`. |
| `ColossusBody` | O corpo procedural: IK de dois ossos nos braços (alvos `Goal[lado]` em mundo), dedos, asas, pelo, colisores do braço direito, `Animate(dt)` chamado pelo controlador. |
| `ColossusBossController` | Estados: Dormant, Awakening, Hunting, GrabCorridor, Offering, Inverting, Raising, Inspecting, ShakeOff, Impaled, Dying. Golpes com teste analítico da mão (caixa em espaço da mão). |
| `ColossusClimb` | Escalada (segurar Shift): média N×N da superfície, passos projetados, mantle, referenciais em superfícies que se movem, `Pinned`, `Suspended`, `ForceGrip`. Shift no chão sem pelo = deslizar (`PlayerMotor.AltSlideHeld`). |
| `ParkourVault` + `MotionWarp` | Vault/mantle automáticos; arcos com alvo nomeado re-mirado a cada quadro (também o salto até à testa). |
| `HoldToSurvive` | Fase 2: Warning → Lift → Shake → Flip → InvertedShake → FlipBack → Lower → Release. |
| `AbyssKillZone` | A única morte: cair `killDrop` m abaixo do último apoio. Fade branco, respawn em C0–C4 ou C5 (no braço erguido). `ForceDeath` quando largar é fatal. |
| `SwordImpaleQTE` | Lead → Window (ESPAÇO) → Leap → Impale → Mash → Done. Pilota a Espada do Éden (`ExternallyDriven`). |
| `Act4HUD` | HUD de banda desenhada a preto e branco: explosões de aviso, tecla SHIFT — GRAB, anel do QTE, barra do cravar, fades. |
| `BlackHoleEndingSequence` | O fim (fases A–D) e o carregamento do epílogo. |
| `ShellFur`, `ClimbableSurface`, `MovingSurface`, `AbyssKit`, `AbyssAtmosphere`, `AbyssAudio`/`AbyssSynth` | Pelo em conchas e aletas, marcas de superfície, kit de malhas e materiais, céu, som sintetizado. |

**Ordem de execução:** Act4Director −80 · HoldToSurvive −74 · ColossusBossController e ManifoldProceduralWorld −70 · ColossusClimb −60 · ParkourVault −58 · MotionWarp −57 · AbyssKillZone −55 (LateUpdate) · PlayerCamera −50 · PlayerMotor 0 · SwordImpaleQTE 20.

**Regras do projeto:** domain reload desligado (estáticos zerados em `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]`); `Physics.autoSyncTransforms` desligado (`Physics.SyncTransforms()` depois de mover colisores ou o jogador à mão); `queriesHitTriggers` ligado (todas as consultas passam `QueryTriggerInteraction.Ignore`); o CharacterController nunca roda (o rolar da câmara vai por `PlayerCamera.ExtraRoll`); `PlayerMotor.ExternalControl = true` quando outro sistema mexe no jogador; ligar `ColossusClimb.Suspended` antes de outro sistema pegar no jogador.

---

## 2. Números principais (Inspector do `Act4Director` > Tuning)

| Grupo | Valores |
|---|---|
| Morte e respawn | `killDrop` 12 m, `killFloor` −45, fade 0,22 + 0,18 + 0,45 s, `respawnGrace` 3 s |
| Golpes | intervalo 4,5–7 s, só acima de 3 m; varrimento: aviso 1,3 s, passada 0,5 s em 18 m, palma 0,15 m acima da laje; golpe: segue 1,1 s, trava 0,45 s, cai 0,28 s, raio 4,5 m; empurrão 21 m/s para fora + 10 m/s para cima |
| Corredor | aviso 1,6 s, tolerância 0,35 s, levantar 0,8, abanar 1,2, virar 1,1, abanar virado 1,4, desvirar 1, pousar 0,8 s; sobe 5 m |
| Escalada | alcance 2,6 m, 5,5 m/s, olhos a 0,85 m da superfície, grade 3×3 a 0,45 m, impulso 9 m/s × 0,26 s |
| Braço | vira a 40% do pelo ou aos 7 s; aviso 1,2, rolar 1, abanar 1,6 s; erguer 2,2 s |
| QTE | tempo a 20%, espera 0,45 s, janela 1,6 s reais; salto 0,75 s de jogo a 35%, arco de 3 m |
| Cravar | +0,085 por clique, −0,1/s, −0,06 por tranco |

---

## 3. Arte e shaders

- **Tinta e papel:** `Shaders/AbyssBlock.shader` + `AbyssCommon.hlsl` (blocos com contorno, tracejado e papel), `InkSurface.shader` (superfícies curvas: máscara, anéis, lâminas, dedos, mantos e penas que ondulam), `InkFur.shader` (pelo em conchas), `AbyssSky.shader` (céu de papel). Materiais em `Resources/Act4/Act4_*.mat` (definidos em `AbyssKit.CreateMaterial`).
- **Pós-processamento:** `Generated/WRATH_Act4_PostFX.asset` (saturação −100, contraste 22, vinheta preta); o `Act4Director.ApplyInkGrade` força o mesmo em jogo.
- **Fim:** `BlackHoleDisk.shader` (anel branco) e `BlackHoleLens.shader` (lê a Opaque Texture, que a câmara liga só no fim).
- **Epílogo:** `Valley*.shader`, `StreamWater.shader`, `ValleyShaft.shader`, `ValleyCommon.hlsl`, `PS2Dither.hlsl`; materiais em `Resources/Epilogue`.

---

## 4. Afinar no Unity

Usa os **Debug Start** para testar cada fase. O que foi calculado no papel e provavelmente precisa de ajuste:

| O quê | Onde | Nota |
|---|---|---|
| Justiça do varrimento | `sweepHeight` 0,15, `sweepTime` 0,5, `sweepLength` 18; *JUMP!* com `SweepEta ≤ 0,55 s` | Janela de salto ≈ 0,3 s. Junto a muros a mão passa mais alta (deslizar por baixo). |
| Frequência dos golpes | `attackInterval` (4,5; 7), `attackMinHeight` 3 | |
| Mão na laje do topo | `ColossusBossController.BeginOffer()` | Palma a θ = lerp(início, fim do topo, 0,7). Pelas contas o pulso fica a ~18 m do ombro (alcance 40 m) e o antebraço sobe ~60° para fora, por cima do abismo. Os dedos (sem colisor) chegam ao início do topo, onde fica o respawn C4: confirmar que não incomoda. |
| Virar o braço | `inversionAt` 0,4 ou `inversionAfter` 7 s | Eixo = a frente do antebraço. Ver se a câmara (`ColossusClimb.ApplyYawCarry`) não gira demais. |
| Braço erguido | `RaisedGoal()`: pulso (−3; 43; 15) e cotovelo (17; 42; 16) no espaço da raiz | Jogador a ~11–13 m da testa. |
| Fim do salto | `SwordImpaleQTE.PerchLocal` (0; −1,45; 1,35) no espaço da testa | |
| QTE | `qteSlowmo` 0,2, `qteLead` 0,45, `qteWindow` 1,6 (reais), `warpTime` 0,75, `warpSlowmo` 0,35 | |
| Cravar | `mashPerPress` 0,085, `mashDecay` 0,1, `mashStruggle` 0,06 | ≈ 12–15 cliques. |
| Agarrar | `grabReach` 2,6, `gripDistance` 0,85, `climbSpeed` 5,5, `hopUp` 9 | |
| Asas | — | Pelas contas as asas passam 20 m acima do arco de deslizar (θ −26°…−55°); confirmar a olho. |
| Epílogo PS2 | `ambientSunGlow` 0,22; raios: `Epilogue_Shafts.mat` (`_Intensity` 0,22, `_NearFade` 6), `shaftCount` 36 | Os raios e o brilho do SH nunca foram vistos: ajustar a olho (`sunShafts` desliga os raios). |
| Duração | — | Cronometrar da queda ao buraco negro: o alvo é 2–3 min. |

**Corrigido na revisão (2026-12-05):** a laje do corredor tinha beirais de 0,8 m por fora (dava para contornar a Fase 2); R com a espada cravada fazia a escalada agarrar o braço enquanto o QTE prendia o jogador à testa; o evento do braço virado podia disparar duas vezes; o ShakeOff podia ficar preso sem ninguém no braço; cair com a mão já pousada fazia-a saltar e pousar outra vez.
