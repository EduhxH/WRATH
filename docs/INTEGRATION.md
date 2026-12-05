# Contrato de integração: Atos 1-2 ↔ Ato 3 ("Run for Your Life")

Este documento é para quem faz o Ato 3. Explica o que o jogador partilhado faz, os eventos públicos
e como o jogador chega à tua cena quando o chão da arena do Ato 2 cai.

## Pastas: quem mexe em quê

| Pasta | Dono | O que tem |
|---|---|---|
| `Assets/Shared/` | os dois (combinem antes de mudar) | `Prefabs/Player_Master.prefab`, `Scripts/LevelEvents.cs` (eventos), `Scripts/LevelHandoff.cs` (passagem de cena) |
| `Assets/_Wrath/` | os dois (base do jogo) | movimento, armas, vida, HUD, menus, gore, o Anjo (`FallenAngelBoss`) |
| `Assets/Level1_2_Core/` | Atos 1-2 | lobby, arena do Anjo, transição Espelho d'Água, quebra do chão, cena `Level1_2.unity` e a cena de teste `Level3_Stub.unity` |
| `Assets/_Wrath/Scripts/Act3/`, `Assets/_Wrath/Scenes/` | Ato 3 | a cena `WRATH_Act3_RunForYourLife.unity` (montada por **WRATH → Criar Ato 3**), a perseguição e os perigos |

Regra: não editar ficheiros da pasta do outro. Mudança em `Shared/` ou `_Wrath/` → avisar antes, porque afeta os dois níveis.

## O jogador partilhado: `Player_Master`

`Assets/Shared/Prefabs/Player_Master.prefab`. Arrasta-o para a tua cena. Componentes principais:

- **`PlayerMotor`** (movimento, `CharacterController`, pivô nos pés):
  - correr: 16 m/s (o jogo é rápido, não há tecla de correr: andar já é correr);
  - salto (Espaço) com coyote time, 3 saltos na parede;
  - dash (Shift), 3 cargas, invulnerável durante o dash;
  - **slide (Ctrl ou C, segurar)**:
    - o collider baixa de 1,9 m para 0,9 m (`slideHeight`);
    - os olhos descem de 1,65 m para 0,65 m e a câmara inclina 5° (`PlayerCamera.slideTilt`);
    - a velocidade sobe para 24 m/s (`slideSpeed`); saltar durante o slide mantém essa velocidade;
    - para passar por baixo de obstáculos do teto, deixa pelo menos 1 m livre.
  - API útil: `IsSliding`, `IsGrounded`, `IsDashing`, `Velocity`, `CurrentHeight`, eventos `SlideStarted`, `Jumped`, `Dashed`, `Landed`.
  - `AddImpulse(Vector3)` empurra o jogador (knockback, "rubber banding"); `Teleport(pos, rot)` move-o sem física.
- **`PlayerHealth`**: 100 de vida, `TakeDamage(DamageInfo)`, `Heal`, `IsDead`. A morte dispara `GameEvents.PlayerDied`.
- **`PlayerWeapons`**: Espada do Éden, escopeta, pregadora e lança-foguetes (teclas 1-4). `startArmed` diz se começa com arma na mão; na passagem do Ato 2 isso vem do estado do jogador.
- **`PlayerParry`** (F): devolve projéteis.
- `WrathPlayer.Instance` dá acesso a tudo: `.Motor`, `.Camera`, `.Health`, `.Weapons`.

O prefab é gerado por código (menu **WRATH → Gerar Player_Master (prefab)**). Se precisares de mudar algo nele, combina primeiro: gerar de novo apaga mudanças feitas à mão.

As camadas 30 e 31 ficam reservadas para a transição Espelho d'Água (Atos 1-2): durante ela, a arma na mão passa para a camada 30 e o reflexo do jogador usa a 31. Não as uses no `Player_Master`.

Para causar dano ao jogador a partir de um obstáculo:

```csharp
var p = Wrath.Player.WrathPlayer.Instance;
p.Health.TakeDamage(new Wrath.Core.DamageInfo(25f, hitPoint, pushDirection, Wrath.Core.DamageType.Environment, gameObject, false, 12f));
```

## Eventos públicos (`Wrath.Shared.LevelEvents`)

| Evento | Quando | Quem dispara |
|---|---|---|
| `OnLevel1WaterEntered` | o jogador, já armado, entra na água do poço do lobby | Atos 1-2 (`Level12Flow`) |
| `OnBossPhase1Defeated` | o Anjo perde a 1ª barra de vida (50%) e grita; o chão começa a cair e a tua cena começa a carregar | o Anjo (`FallenAngelBoss`) |
| `OnTriggerLevel3Transition` | o jogador cai no `Trigger_To_Level3`, 30 m abaixo da arena; a tua cena é ativada | Atos 1-2 (`Level12Flow`) |
| `OnLevel3Spawned(Transform spawn)` | o jogador já está no teu `Spawn_Start` | `LevelHandoff` |

Ouvir um evento (lembra de cancelar no `OnDisable`):

```csharp
void OnEnable()  => Wrath.Shared.LevelEvents.OnLevel3Spawned += StartChase;
void OnDisable() => Wrath.Shared.LevelEvents.OnLevel3Spawned -= StartChase;
void StartChase(Transform spawn) { /* o Anjo começa a perseguir */ }
```

Os eventos de gameplay (dano, mortes, parry, mensagens no ecrã) estão em `Wrath.Core.GameEvents`.

## O que a tua cena precisa ter

1. Nome **`WRATH_Act3_RunForYourLife`** (o `LevelHandoff` também aceita `Level3_Backrooms`), adicionada em **File → Build Profiles → Scene List** (qualquer posição depois da 0; a 0 é `Level1_2`). Já está na lista.
2. Um GameObject chamado **`Spawn_Start`**. O eixo Z dele (seta azul) aponta para onde o jogador vai correr.
3. Uma instância do **`Player_Master`**.
4. Um GameObject com o componente **`GameDirector`** (deixa `autoStart` ligado e arrasta o jogador para o campo `player`). Ele dá HUD, pausa (Esc), configurações, ecrã de morte, reiniciar (R) e o save. Opcional: `RetroRenderSettings` no mesmo objeto (pixels estilo PS1 e névoa) e um `Volume` global com `_Wrath/Generated/WRATH_PostFX.asset`. No Ato 3 quem faz isso é o **`Act3Director`** (implementa `IGameFlow`, não usa o `GameDirector`).

A cena `Assets/Level1_2_Core/Scenes/Level3_Stub.unity` é um exemplo mínimo com tudo isto.

## O que chega à tua cena (`LevelHandoff`)

Quando o jogador cai no `Trigger_To_Level3`:

- a tua cena é ativada (já foi pré-carregada em segundo plano durante a queda do chão);
- o teu `Player_Master` vai para o `Spawn_Start`, virado para o Z dele, com a câmara 8° inclinada para baixo;
- recebe uma velocidade inicial de corrida (16 m/s) para a frente;
- mantém a vida (e o "dano duro") e a arma na mão que tinha na arena;
- é disparado `OnLevel3Spawned`.
- o `Act3Director` ouve esse evento: a queda de entrada do Ato 3 fica mais curta e a tela abre mais rápido (o jogador já vem caindo).

Abrir a tua cena diretamente no editor também funciona: o jogador começa onde o puseste, sem passagem.
Na tua cena, **R** recarrega a tua cena e **Title Screen** (menu de pausa) volta à cena 0 (o lobby).

Enquanto a tua cena não estiver no Build Profile, o jogo usa a `Level3_Stub` para testar a queda.

## Testar a passagem

1. Abre `Assets/Level1_2_Core/Scenes/Level1_2.unity`.
2. No objeto `GameDirector`, liga **Start In Arena** (componente `Level12Flow`) para começar direto na arena.
3. Play. Quando o Anjo descer, no Inspector do `FallenAngel_Boss` clica com o botão direito no componente → **Testar: Fim da Fase 1 (quebra o chão)**.
4. O chão cai, o jogador cai no vazio estrelado (névoa azul-escura, partículas e raios dourados) e chega ao `Spawn_Start` do Ato 3 (ou da `Level3_Stub`).

## Ato 3 → Ato 4

A porta do templo é a saída: a sala de luz, a tela fica branca, a câmera gira 180° (ou mais 90° se o jogador já estava de cabeça para baixo) e aparece o card **ACT IV — UP IS DOWN**. Se a build tiver uma cena chamada **`WRATH_Act4_UpIsDown`**, ela é carregada (`Act3Director.Act4Scene`); senão, o jogo volta ao título.

- A cena é criada por **WRATH > Criar Ato 4 (Up is Down)**, que também a põe no fim das Build Settings.
- Só a vida passa: antes de trocar de cena, o `Act3Director` chama `LevelHandoff.StashPlayer`, e o `Act4Director` lê com `LevelHandoff.TakeStashedPlayer` (no mínimo metade da vida, dano duro até 25%). A arma decide-a o Ato 4: só a Espada do Éden.
- O Ato 4 começa sempre com a queda pelo céu até à praça (o `Spawn_Start` da cena marca a praça). Como o Ato 3 já mostrou o card, o Ato 4 não o repete.
- Abrir o Ato 4 diretamente no editor também funciona: vida cheia e com o card.

## Ato 4 → Epílogo

Partido o terceiro Sigilo, começa o buraco negro (`BlackHoleEndingSequence`, ~12 s). No primeiro quadro, `Act4Director.LoadEpilogueAsync` começa a carregar em segundo plano a cena **`WRATH_Epilogue_Valley`** (procurada pelo nome nas Build Settings), sem a ativar.

- No ecrã preto final, a cena é ativada. O fim do Ato 4 deixa `AudioListener.volume` a zero; o `EpilogueDirector` repõe-no pelas Configurações (`GameSettings.Apply`) e o som do vale sobe enquanto o jogador acorda.
- Nada passa para o epílogo: sem armas, sem HUD, sem dano. O jogador acorda no ponto que o `ValleyBuilder` calcula (entre o trilho e o riacho); o `Spawn_Start` da cena é criado nesse mesmo ponto.
- Sem o epílogo na build, aparece **THE END** e o jogo volta ao título.
- Depois dos créditos, **Esc** volta ao título (`EpilogueDirector.menuScenePath`, a `Level1_2`).
- A cena é criada por **WRATH > Criar Epílogo (Vale)** (o **Criar Ato 4** também a cria, se faltar). Guia completo, números e checklist: `docs/ACT4_UP_IS_DOWN.md`.
