# Ato 4 — Up is Down (e o epílogo no vale)

O jogador atravessa a luz da porta do templo do Ato 3 e cai num **céu infinito de arquitetura branca**: ilhas de lajes e pilares creme com contorno escuro, escadas que não levam a lado nenhum e espirais de blocos vermelho-escuros e azul-petróleo com fissuras ciano a flutuar no vazio pastel. O mundo **monta-se sozinho** à volta do jogador. O Anjo Caído chega, **absorve centenas de blocos** e torna-se o **Serafim Colossal** (~56 m, 6 asas). Para o vencer, reflete a luz da Espada do Éden nos olhos dele: o Colosso irrita-se, mergulha e **apoia a asa na ilha como rampa**. Sobes, agarras as runas douradas com a estamina a acabar e cravas a espada nos **3 Sigilos**. No fim nasce um **buraco negro**: câmara lenta, implosão, disco de acreção, sucção em espiral, clarão. Acordas deitado na relva de um **vale ao entardecer**, sem armas e sem HUD, e andas livremente enquanto sobem os créditos.

**Estética:**
- Ato 4 (imagens de referência 1-2): arquitetura branca/creme com contorno escuro (desenho técnico), céu pastel pêssego → creme → ciano que é também a névoa, espirais vermelho-escuras e azul-petróleo com brilhos ciano.
- Epílogo (imagens 3-4): colinas verdes, árvores frondosas, fetos, trilho de terra com cerca rústica, riacho limpo com pedras de musgo, sol dourado baixo com *lens flare*.
- Continua o visual PS1 do resto do jogo: resolução interna de 50%, texturas pequenas com filtro *Point*, tudo gerado em código.

---

## Como testar

1. No Unity, menu **WRATH > Criar Ato 4 (Up is Down)**. Cria (ou recria) `Assets/_Wrath/Scenes/WRATH_Act4_UpIsDown.unity` e põe-na no fim das Build Settings. Se o epílogo ainda não existir, cria também `WRATH_Epilogue_Valley.unity` (o fim do Ato 4 carrega-o em segundo plano).
2. **WRATH > Jogar Ato 4** abre a cena e carrega em Play.
3. No objeto `Act4Director` da cena:
   - **Skip Intro**: começa de pé na praça, com o Colosso já formado.
   - **Debug Start Sigil** (0, 1 ou 2): começa num Sigilo, com o Colosso a voar (os anteriores já partidos).
   - **Debug Ending**: salta direto para o buraco negro e o epílogo.
4. **WRATH > Criar Epílogo (Vale)** / **WRATH > Jogar Epílogo** para o vale sozinho.
   - No `[Valley]`, botão direito no componente `ValleyBuilder` > **Construir prévia (não salva na cena)** mostra o vale inteiro no editor, para level design. **Limpar prévia** apaga-o.
   - No `EpilogueDirector`, **Skip Wake Up** começa já de pé.
5. Antes de uma build, corre **WRATH > Utilitários > Gerar Materiais do Ato 4** e **Gerar Materiais do Epílogo** (os menus *Criar* já o fazem). Os materiais ficam em `Assets/_Wrath/Resources/Act4` e `Assets/_Wrath/Resources/Epilogue`, e a build não perde variantes de shader.

**Controlos do Ato 4:**

| Ação | Teclado e rato | Comando |
|---|---|---|
| Andar / saltar | WASD / Espaço | analógico esquerdo / A |
| Erguer a espada (bússola de luz, reflexo nos olhos) | segurar botão direito | segurar LT |
| Carregar a estocada / cravar (também agarrado) | segurar e largar o botão esquerdo | segurar e largar RT |
| Agarrar as runas douradas | andar contra elas, ou Shift | andar contra elas, ou RB |
| Largar | Shift agarrado | RB agarrado |
| Salto agarrado, gasta 6 de estamina (com W: impulso pela parede acima, volta a agarrar sozinho; sem W: salto para trás) | Espaço agarrado | A agarrado |
| Pausa | Esc | Start |
| Recomeçar no último Sigilo | R (na pausa ou depois de morrer) | Select |

Não há dash no Ato 4: o Shift agarra e larga, e o anel de estamina substitui os traços de stamina do HUD. Para o agarrar clássico (segurar o botão para ficar pendurado), liga `holdToGrip` no Tuning; as dicas mudam com ele.

---

## Fluxo do nível

1. **Queda de entrada.** Vindo do Ato 3 (ou do começo), o jogador cai devagar pelo céu pastel (sem rede de resgate nem pontes durante a queda) e aterra na praça central. Só aparece o cartão **ACT IV / UP IS DOWN** se não veio do Ato 3 (o Ato 3 já o mostra).
2. **O mundo monta-se.** As ilhas a menos de 72 m montam-se em onda de dominó (cada bloco sobe, passa do ponto e encaixa com um som geométrico). Olhar para o vazio da borda de uma ilha durante 0,7 s desdobra uma ponte de 20 a 34 m na direção do olhar.
3. **Cair = plataforma abaixo.** Quem cai do mundo não morre: 9 m abaixo do último chão (ou depois de 1,2 s a cair) monta-se uma ilha de resgate por baixo, com o colisor já lá no primeiro quadro. Depois ela sobe de volta à altura da luta em 3,6 s.
4. **O Anjo chega** 4,5 s depois de aterrar (aos 1,5 s aparece a dica das pontes), surge no céu e **puxa os blocos** das espirais e das ilhas distantes durante 7 s até virar o Serafim Colossal. Começa a música `music_epic`.
5. **Ele voa em círculo** (raio 90 m, altura 30 m) e ataca de 14 a 20 s: rajada da asa (empurra e tira 6) ou chuva de blocos (marcas no chão, tira 14).
6. **Luz nos olhos.** Segurar o botão direito ergue a espada: a luz da lâmina é a **bússola**: fica mais forte quanto mais a mira se alinha com o alvo do momento (os olhos, a rampa ou o Sigilo) e toca um sino quando trava. Aponta-a aos olhos dentro de um cone de 11° durante 0,7 s: ele irrita-se, **mergulha** (2,6 s) e **apoia a asa de baixo na ilha como rampa** durante 6 s. Enquanto o jogador está na asa, a rampa aguenta até 12 s a mais.
7. **Subida.** Sobe a asa a correr. Nas costas, anda contra a faixa de runas douradas e o jogador agarra-se sozinho (ou Shift); Shift larga. O anel de estamina gasta devagar agarrado e um pouco mais depressa durante um **tremor** (1,4 s de aviso e 1,6 s de tremor; no aviso, quem está de pé no Colosso fora de uma placa creme agarra-se sozinho à runa mais perto). Placas creme são descanso: a estamina volta e o tremor não arremessa quem está nelas. **Cair do Colosso enquanto ele voa devolve o jogador à última placa creme** (clarão branco, *CAUGHT*).
8. **Sigilos (2 estocadas cheias cada, mais se não carregar até ao fim; também se crava agarrado; cada Sigilo partido é um checkpoint):**
   - **Sigilo I**, na omoplata direita, ao lado da faixa de runas: crava-se agarrado à faixa. Partido, **paralisa a asa de cima direita**, que fica rígida e horizontal: uma ponte de descanso.
   - **Sigilo II**, no núcleo das costas, num nicho com tampa entre duas barbatanas. Da placa creme em cima da omoplata desce-se uma **escada de 4 placas creme** atrás das costas (degraus de 1,5 m) até à plataforma do núcleo. Partido, a barbatana direita recolhe-se e do núcleo anda-se até à faixa de runas. Depois dele entra `music_wrath`.
   - **Sigilo III**, na coroa (31,5 m). Tremores de 9 a 13 s (2 s cada): faixa de runas até ao topo → placa creme na gola, à direita do pescoço → runas do lado direito da cabeça → topo da cabeça.
9. **Buraco negro → epílogo** (ver abaixo).

### O fim: buraco negro

| Fase | Tempo (real) | O que acontece |
|---|---|---|
| A | 1,8 s | Câmara lenta (20%), o Colosso congela, o núcleo acende-se e o corpo treme cada vez mais. |
| B | 2,2 s | Implosão: clarão, os blocos soltam-se em todas as direções e nasce o buraco (esfera preta, disco de acreção branco-dourado inclinado para a câmara, lente gravitacional). O jogador é atirado 18 m para trás. |
| C | 5,5 s | Os blocos são sugados; o jogador entra em espiral (220°), o FOV estica até +62°, a câmara rola, o som passa num filtro passa-baixo com distorção e cai em silêncio nos últimos 30%. Clarão branco no fim. |
| D | ~3 s | Branco, depois preto e silêncio. O epílogo (já carregado em segundo plano) é ativado. |

### O epílogo

Ecrã preto, o som do vale sobe (água, brisa, pássaros) e os olhos abrem-se com um piscar: o jogador está deitado na relva entre o trilho e o riacho, a olhar para o céu pela copa de uma árvore grande. Senta-se, levanta-se a olhar para o trilho e para o sol (o *lens flare* entra aqui) e fica livre: anda a 4,6 m/s, sem armas, sem HUD e sem música. Os créditos sobem do lado direito durante 110 s e param em **THANK YOU FOR PLAYING**. Depois disso, **Esc** escurece e volta ao título; antes disso, Esc é a pausa normal.

---

## 1. Arquitetura

Tudo em `Assets/_Wrath/Scripts/Act4/` (namespace `Wrath.Act4`) e `Assets/_Wrath/Scripts/Epilogue/` (`Wrath.Epilogue`). A cena só tem o jogador, a luz, o pós-processamento e o diretor; o resto é montado em runtime.

| Script | Faz | Ordem |
|---|---|---|
| `Act4Director` | Fluxo do ato (queda, chegada do Anjo, dicas, checkpoints, morte, pausa, `IGameFlow`). Cria o mundo, o Colosso, a escalada, a espada, o HUD e o menu. Carrega o epílogo. | −80 |
| `BlockAssembler` | Todos os blocos que se montam (onda de dominó, *overshoot*, flash, som). | −75 |
| `ManifoldProceduralWorld` | Ilhas, pontes do olhar, ilhas de resgate ("cair = plataforma abaixo"), espirais e megaestruturas distantes. | −70 |
| `ColossusBossController` + `ColossusBody` + `Sigil` | Máquina de estados do Colosso (dormente, transformação, voo, irritado, mergulho, rampa, passeio, atordoado, morte), tremores, ataques, Sigilos. O corpo é ~340 blocos em ossos animados. | −70 |
| `ColossusClimbAndStamina` + `ClimbableSurface` + `MovingSurface` | Agarrar runas (também sozinho), trepar, salto agarrado, anel de estamina, ser arremessado no tremor, resgate para a última placa creme, transporte em cima do corpo em movimento. | −60 |
| `SotCSwordController` | Erguer a espada (bússola de luz e reflexo nos olhos), estocada carregada, procura do Sigilo, pose da lâmina. | 20 |
| `Act4HUD` | Anel de estamina, anel da carga, brilho de foco, mensagens, dicas, fade. | — |
| `BlackHoleEndingSequence` | As 4 fases do fim e a passagem para o epílogo. | — |
| `AbyssAtmosphere`, `AbyssKit`, `AbyssAudio`, `AbyssSynth` | Céu, névoa e luz globais; materiais e malhas; som 3D; sons sintetizados em código. | — |
| `Act4Tuning` | Todos os números (no Inspector do `Act4Director`). | — |
| `EpilogueDirector` | Acordar, créditos, pausa, saída para o título (`IGameFlow`). | −80 |
| `ValleyBuilder` + `ValleyKit` + `MeshBatch` | Gera o vale (terreno, riacho, cerca, árvores, pedras, folhagem, colinas distantes, paredes), a luz, o céu e a névoa. | −90 |
| `RetroLensFlare`, `CreditsRoll`, `EpilogueAmbience` | O *flare* do sol, os créditos, o som do vale. | 1000 / — / — |

Ficheiros partilhados que mudaram para o ato (tudo desligado por omissão, os outros atos não mudam): `WrathInput` (`GrabHeld`/`GrabPressed`: Shift / RB), `PlayerMotor` (`dashEnabled`, `ExternalControl`), `PlayerWeapons` (`switchingLocked`), `SwordOfEden`/`Weapon` (`ExternallyDriven`, ponta, base, luz e pose de repouso da lâmina), `EnemyHealth` (`SetHealth`, para a barra do Colosso ser a soma dos Sigilos), `WrathHUD` (`SetStaminaPipsVisible`), `LevelHandoff` e `Act3Director` (a vida e o dano duro passam do Ato 3 para o Ato 4).

---

## 2. Números (Inspector do `Act4Director` > Tuning)

| Grupo | Valor | Notas |
|---|---|---|
| Mundo | raio de montagem 72 m; praça 24 m; 0,42 s por bloco; onda +0,018 s/m | |
| Ponte do olhar | 0,7 s a olhar; 20-34 m; 30 m/s; até 8 pontes | a ponte corre mais depressa do que o jogador (16 m/s) |
| Resgate | 9 m abaixo ou 1,2 s a cair; ilha de 9 m; sobe em 3,6 s; até 3 ilhas | mais funda quanto mais depressa se cai (+0,45 m por m/s) |
| Ritmo | dica das pontes 1,5 s depois de aterrar; o Anjo chega 3 s depois; transformação 7 s; dica do reflexo 1,5 s depois dela | para uma apresentação de 5 minutos: o ato todo em 2 a 3 minutos |
| Voo | raio 90 m, altura 30 m, 12 m/s; com o jogador em cima: raio 55 m, 5 m/s, inclinação até 8° | |
| Acesso | luz nos olhos 0,7 s num cone de 11°; mergulho 2,6 s; rampa 6 s (+12 s com o jogador na asa); decolagem 2,6 s | |
| Tremores | aviso 1,4 s; 1,6 s; de 16 a 24 s em cima (Sigilos I e II); de 9 a 13 s e 2 s no Sigilo III; 10% de chance de tremer logo depois de uma estocada | |
| Ataques | de 14 a 20 s; chuva de blocos 14; rajada 6; atordoado 2 s depois de cada Sigilo | |
| Escalada | alcance 2 m; 5 m/s (45% no tremor); agarra sozinho (`autoGrab`); Shift alterna (`holdToGrip` desligado); placas creme seguras no tremor (`restIsSafe`); resgate 6 m abaixo do último apoio (`returnToBody`, `returnDrop`) | nunca agarra através de uma parede |
| Estamina | 100; gasto agarrado 2,5/s (×2 no tremor); recupera 60/s no descanso, 80/s numa ilha, 30/s noutras partes do corpo; salto agarrado 6 | arremessado depois de 1,2 s de pé num tremor, fora das placas creme |
| Espada | carga 0,7 s; estocada 0,18 s; alcance 3,4 m; dano 55 × (0,15 + 0,85 × carga^1,5); Sigilo com 100 | 2 estocadas cheias (3 ou mais se não carregar até ao fim) |
| Cura | até +6 por estocada que acerta (de 40% a 100%, conforme a carga); +35 de vida e de dano duro por Sigilo | |

---

## 3. Guia de arte e de shaders

### Paleta

| Uso | Cor | Hex (aprox.) |
|---|---|---|
| Arquitetura (osso) | `AbyssKit.Bone` | `#F2EDE0` |
| Moldura recuada (creme) | `AbyssKit.CreamColor` | `#EDE0C7` |
| Contorno / juntas (tinta) | `AbyssKit.Ink` | `#1C1A1F` |
| Espiral vermelha | `AbyssKit.DeepRed` | `#731214` |
| Espiral petróleo | `AbyssKit.Petrol` | `#0D404D` |
| Fissuras e brilho ciano (HDR) | `AbyssKit.CyanGlow` | (0,35; 2,2; 2,6) |
| Runas / Sigilos (ouro HDR) | `GoldGlow`, `SigilColor` | (2,6; 1,75; 0,7) / (3,2; 2,5; 1,4) |
| Céu: zénite → horizonte → nadir | `AbyssAtmosphere` | `#FABD94` → `#FCF7EB` → `#8CC7D6` |
| Vale: sol / névoa | `ValleyBuilder` | (1; 0,76; 0,5) / `#F0B880` |

Regra: o **branco** é a arquitetura; o **ouro** é só o que se usa (runas, Sigilos, a espada); o **ciano** é energia; o **vermelho/petróleo** é o abismo. No vale, o verde é quente (relva ao sol) e as sombras são lilás (céu ao fim da tarde).

### Shaders do Ato 4 (`Assets/_Wrath/Shaders`)

- **`WRATH/AbyssBlock`** (URP, opaco). O bloco de tudo. Feito para o cubo unitário do `AbyssKit` (vértices em ±0,5, normal por face): os contornos e os padrões saem da posição no objeto × escala, por isso têm a mesma espessura em blocos de qualquer tamanho.
  - `_Pattern`: 0 liso, 1 painéis, 2 nervuras, 3 moldura recuada, 4 runas brilhantes (superfície escalável do Colosso), 5 fissuras ciano (espirais).
  - `_LineWidth` em metros com mínimo em píxeis (`_LinePixels`), a apagar-se até `_LineFade`.
  - Névoa = cor do céu nessa direção (`AbyssCommon.hlsl`): o infinito dissolve-se no céu sem emenda.
  - `_Flash` (MaterialPropertyBlock) acende o bloco enquanto se monta. Compatível com o SRP Batcher e com instancing.
- **`WRATH/AbyssSky`** (skybox): degradê pastel, sol de bruma sem disco (`_SunGlow`), faixas de neblina (`_Bands`). As cores são globais.
- **`AbyssCommon.hlsl`**: as globais `_AbyssZenith/Upper/Horizon/Lower/Nadir`, `_AbyssFog`, `_AbyssSun`, `_AbyssSunColor`, `_AbyssAmbSky/Ground` e `_AbyssHole`, escritas pelo `AbyssAtmosphere` (também no editor). Muda as cores no `AbyssAtmosphere`, nunca nos materiais.
- **`WRATH/BlackHoleDisk`**: disco de acreção num quad deitado. Rotação kepleriana (o lado de dentro gira mais depressa), braços em espiral, Doppler (`_Doppler`: o lado que vem para a câmara fica mais claro). A transparência é um pontilhado de Bayer 4×4 com recorte, à PS1: o disco fica na fila dos opacos para entrar na `_CameraOpaqueTexture`.
- **`WRATH/BlackHoleLens`**: lente gravitacional num quad virado para a câmara. Lê a `_CameraOpaqueTexture` (a sequência liga a *Opaque Texture* na câmara) na posição da lente pontual, `fonte = x − xE²/x`: o lado de trás do disco aparece por cima do buraco, com sombra preta e anel de fotões.

### Shaders do epílogo

Todos usam `ValleyCommon.hlsl`: sol com sombras + hemisfério (`_ValleyAmbSky`/`_ValleyAmbGround`) e o vento `_ValleyWind` (direção xy, força em m, frequência), escritos pelo `ValleyBuilder` (o `EpilogueAmbience` faz as rajadas). Névoa linear do Unity (o `RetroRenderSettings` respeita a opção das Configurações).

| Shader | Para | Cor de vértice | Notas |
|---|---|---|---|
| `WRATH/ValleyTerrain` | chão | r = terra (trilho), g = margem húmida, a = oclusão | texturas projetadas de cima (XZ do mundo), grama + terra + variação grande |
| `WRATH/ValleyFoliage` | copas, fetos, relva, flores | r = peso do balanço (0 base → 1 ponta), g = variação de tom, a = oclusão | recorte alfa, dupla face, contraluz dourado (`_Translucency`); `_KeepNormals` = 1 na relva (normal para cima) e nas copas (normal esférica); a sombra e a profundidade também balançam |
| `WRATH/ValleyProp` | pedras, troncos, cerca | rgb = tom, a = oclusão | triplanar, musgo nas faces de cima (`_Moss`: 1 nas pedras do riacho, ~0,1 na casca e na madeira) |
| `WRATH/StreamWater` | riacho | a = profundidade, g = espuma extra | UV.x = metros ao longo da corrente, UV.y = 0..1 de margem a margem; ondinhas, reflexo do céu (Fresnel), faíscas do sol, espuma nas margens e à volta das pedras |
| `WRATH/ValleySky` | céu | — | azul de fim de tarde no zénite → pêssego → ouro no horizonte, sol baixo com halo, nuvens acesas por baixo; `_SunDir` tem de bater com a luz (o `ValleyBuilder` define) |

Os opacos (`AbyssBlock`, `ValleyTerrain`, `ValleyProp`, `ValleyFoliage`) têm passe `DepthOnly`, para quando o URP fizer um pré-passe de profundidade (*Depth Priming*, SSAO por profundidade, vistas do Rendering Debugger). Com a configuração atual do `PC_Renderer` não há pré-passe. Nenhum tem `DepthNormals` (ver os riscos).

**Validação:** os 9 shaders foram compilados com o FXC do Windows (o compilador que o Unity usa para D3D11), com os includes reais do URP 17.6 do projeto, em `vs/ps_4_0` e `5_0` e com cada keyword de `multi_compile` ligada uma a uma: zero erros e zero avisos. O `SimpleLit` e o `Unlit` do próprio URP passaram no mesmo teste, como controlo. Falta vê-los a renderizar no editor.

### Texturas e modelos novos

- **Ato 4:** não há texturas. Peças novas são blocos do `AbyssKit` (cubo unitário escalado) com um dos materiais `Act4_*`. Superfícies escaláveis do Colosso usam `Act4_Rune` + `ClimbableSurface`; placas de descanso usam `Act4_RestPlate`.
- **Vale:** texturas de 64-128 px geradas no `ValleyKit`, filtro *Point*. Os recortes (folhas, fetos, relva, flores) têm mipmaps que **preservam a cobertura** (a copa não "derrete" à distância) e os píxeis vazios com a cor média (sem orla preta). As geradas ficam em `Assets/_Wrath/Resources/Epilogue/Textures` (`.asset`). Para usar uma pintada à mão, abre o material em `Resources/Epilogue` (ex.: `Epilogue_Leaves`) e troca a textura; importa-a em RGBA, *Point*, *Alpha Is Transparency* e *Mip Maps Preserve Coverage* com o mesmo *cutoff* do material. O jogo usa sempre o material de `Resources` quando ele existe.
- **Lens flare:** atlas 2×2 gerado em código (brilho, hexágono, anel arco-íris, raios). Os elementos estão na tabela `Elements` do `RetroLensFlare` (posição na linha sol → centro, tamanho, cor).

### Pós-processamento

| | Ato 4 (`Generated/WRATH_Act4_PostFX`) | Epílogo (`Generated/WRATH_Epilogue_PostFX`) |
|---|---|---|
| Bloom | limiar 1, intensidade 0,85, *scatter* 0,72 | limiar 0,9, intensidade 1,1, *scatter* 0,75, tom quente |
| Tonemapping | Neutral (não amarela o branco) | Neutral |
| Cor | contraste +6, saturação +4 | exposição +0,1, contraste +10, saturação +12, filtro quente |
| Vinheta | 0,18, azul-petróleo | 0,26, castanha |
| Aberração cromática | 0,03 | 0,06 |

### Som

Tudo sintetizado no `AbyssSynth` (sem ficheiros): blocos a encaixar, sinos da bússola, vento, zumbido do núcleo, ronco dos tremores, feixe da espada; no vale, água corrente, brisa e 3 cantos de pássaro. Música do ato: `music_epic` (transformação) e `music_wrath` (depois do Sigilo II). O epílogo não tem música.

---

## 4. Checklist de montagem

### Ato 3 → Ato 4
- [ ] `WRATH_Act4_UpIsDown` está nas Build Settings (o **Criar Ato 4** põe). Sem ela, a porta do templo volta ao título.
- [ ] A porta do templo do Ato 3 chama `Act3Director.GoToAct4`, que procura a cena **pelo nome** (`Act3Director.Act4Scene`).
- [ ] O jogador chega pelo `LevelHandoff`: o `Act4Director` usa a vida com que atravessou (no mínimo metade da vida, dano duro até 25%) e salta o cartão do título (o Ato 3 já o mostrou).
- [ ] A cena do Ato 4 tem `Spawn_Start`, uma instância do `Player_Master`, o `Act4Director` (com `RetroRenderSettings`, névoa do Unity desligada), o `AbyssAtmosphere` com a luz `Sun` e um `Volume` global.

### Colosso: colisores e escalada
- [ ] Enquanto dorme e durante a transformação, o corpo está invisível e **sem colisão** (`SetDormant`/`SetSolid`); só ganha colisão no fim da transformação (`FinishBody`). Ao recomeçar num Sigilo, o `RestoreAtSigil` faz o mesmo.
- [ ] Toda a superfície onde se trepa tem `Act4_Rune` **e** `ClimbableSurface` com um `BoxCollider` não-*trigger*. Os descansos têm `Act4_RestPlate`.
- [ ] Os Sigilos têm um colisor *trigger* para a estocada: a procura do alvo é a única consulta que usa `QueryTriggerInteraction.Collide`. Todas as outras usam `Ignore` (neste projeto as consultas acertam em *triggers* por omissão).
- [ ] O corpo move-se por ossos. Cada parte móvel tem `MovingSurface` + `Rigidbody` cinemático, e o movimento dela é aplicado ao jogador antes do `PlayerMotor`, como num elevador. Quem mexe numa superfície só muda o `transform` no `Update` (ordem ≤ −70); a escalada (−60) chama `Physics.SyncTransforms()` depois, porque `autoSyncTransforms` está desligado.
- [ ] A rota tem folga para o corpo do jogador agarrado (a cápsula do `BodyBlocked`): a faixa de runas está livre de x 1,6 a 3,0 da cinta até à gola, e as runas do lado da cabeça de x 3,4 a 4,5. Mexer em blocos perto da faixa (barbatanas, tampa do nicho, placa da omoplata, trilho, asas) pode voltar a fechá-la.
- [ ] Teste rápido: **Debug Start Sigil** = 0, 1 e 2; em cada um, sobe a rampa, agarra a faixa de runas, aguenta um tremor e parte o Sigilo.
- [ ] Se o Colosso atravessar ilhas ao voar, ajusta `circleHeight` e `roamRadius` no Tuning.

### Epílogo e créditos
- [ ] `WRATH_Epilogue_Valley` está nas Build Settings (o **Criar Ato 4** e o **Criar Epílogo** põem). Sem ela, o fim mostra **THE END** e volta ao título.
- [ ] O carregamento é **assíncrono** (`Act4Director.LoadEpilogueAsync`, pedido no primeiro quadro da sequência final; procura a cena pelo nome) e só é ativado no ecrã preto.
- [ ] O fim do Ato 4 deixa `AudioListener.volume` a zero: o `EpilogueDirector` repõe-no pelas Configurações (`GameSettings.Apply`) e o som do vale sobe com a imagem.
- [ ] A cena tem o `[Valley]` (`ValleyBuilder` com o `Sun`), o `Spawn_Start` no ponto de acordar, o `Player_Master` (a câmara com *far clip* 1500), o `EpilogueDirector` (com `RetroRenderSettings`) e o `Volume` global.
- [ ] Os materiais `Epilogue_*` existem em `Assets/_Wrath/Resources/Epilogue` (sem eles o jogo cria-os em memória, mas a build pode perder variantes de shader).
- [ ] **Créditos:** um som novo do Freesound entra no `ArtSource/sfx/CREDITS.md` **e** na lista `SoundAuthors` do `CreditsRoll`. Outros créditos novos (música, modelos) entram no README e no `CreditsRoll.Build`.
- [ ] Teste rápido: **Debug Ending** no `Act4Director`, ou **Jogar Epílogo** com e sem **Skip Wake Up**.

### Antes de uma build
- [ ] **Gerar Materiais do Ato 4** e **Gerar Materiais do Epílogo** (os menus *Criar* já o fazem).
- [ ] O `Level1_2` continua a ser a cena 0 (o título). O Ato 4 e o Epílogo entram no fim da lista (os menus *Criar* acrescentam-nos); o Ato 3 e o Ato 4 procuram a cena seguinte pelo nome, por isso a ordem entre eles não importa.

---

## 5. Riscos conhecidos e afinação

- **O Colosso pode atravessar ilhas** em alguns ângulos de voo: sobe `circleHeight` ou ajusta `roamRadius`.
- **Escalada fácil de propósito:** o `Act4Tuning` (versão 3) está afinado para uma apresentação de 5 minutos. Para um jogo mais duro: `holdToGrip` ligado, `restIsSafe` e `returnToBody` desligados, mais gasto de estamina e tremores mais frequentes (a versão 1 tinha 7/s ×4,5, um tremor a cada 9 a 14 s e 3 estocadas por Sigilo). Os valores mexidos no Inspector ficam guardados na cena; subir `Act4Tuning.Version` substitui-os pelos padrões do código.
- **Ainda não jogado:** a escalada nova compila e a rota foi medida contra os colisores, mas ninguém a subiu no editor. Agarrar sozinho pode disparar onde não se quer (andar encostado às runas): se acontecer, aperta a condição em `WantsAutoGrab`.
- **Custo do vale:** ~70 mil vértices de terreno em 4 trechos com colisão, ~150 árvores, ~6000 tufos de relva e ~900 fetos, mesclados em poucas malhas por trecho. A relva e os fetos não projetam sombra. Para máquinas fracas: `grassCount`, `fernCount` e `treeCount` no `ValleyBuilder`.
- **Tempo de geração:** o vale gera-se no `Awake` da cena, com o ecrã preto. O tempo aparece na consola (`[ValleyBuilder] vale pronto em ... ms`); ainda não foi medido.
- **Sombras:** a distância vem do URP Asset (SHADOWS: LOW corta para 30 m). As sombras compridas das colinas ao pôr do sol precisam de SHADOWS: HIGH.
- **SSAO:** a feature está no `PC_Renderer`, mas desligada. Se a ligarem com a fonte *Depth Normals* (a que está escolhida), os shaders novos ficam sem oclusão ambiente, porque não têm passe `DepthNormals`. Com *Depth Priming* ou SSAO por profundidade funcionam (têm `DepthOnly`).
- **Epílogo:** os passos soam a pedra (o som de passos do jogador não distingue relva); o *slide* e o *slam* continuam ativos (o motor não tem interruptor para eles); o `ValleyBuilder` escreve o `_SunDir` no material do céu ao gerar (no editor isso toca no `.mat`, sempre com o mesmo valor).
