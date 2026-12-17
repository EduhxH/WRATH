using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Wrath.Core;
using Wrath.UI;

namespace Wrath.Epilogue
{
    /// <summary>
    /// Créditos subindo devagar enquanto o jogador anda pelo vale. Texto em inglês, como o resto do jogo.
    /// Coluna do lado direito (o sol fica à esquerda da trilha) sobre a mesma pincelada de tinta dos menus,
    /// títulos de seção em vermelho espaçado, nomes em Bebas; cada linha some suave nas bordas de cima e de baixo.
    /// Termina parado em "THANK YOU FOR PLAYING".
    /// O conteúdo vem do README (Credits) e do ArtSource/sfx/CREDITS.md (autores dos sons do Freesound).
    /// </summary>
    public class CreditsRoll : MonoBehaviour
    {
        [Tooltip("Segundos do começo até a última linha parar no meio da tela.")]
        public float duration = 110f;

        public bool Running { get; private set; }
        public bool Finished { get; private set; }
        public float Progress => duration > 0f ? Mathf.Clamp01(time / duration) : 1f;
        public event Action Completed;

        /// <summary>Autores das gravações CC0 (Freesound) usadas no jogo, em ordem alfabética.</summary>
        static readonly string[] SoundAuthors =
        {
            "abstraktgeneriert", "Anthousai", "Artmasterrich", "Bird_man", "Breviceps", "cedarstudios", "cinevid",
            "dasBUTCHER84", "Fission9", "GaussTheWizard", "gprosser", "harrisonlace", "Jarusca", "jawbutch", "JewTwinz",
            "Jofae", "JollyGreenZ", "JustInvoke", "Kreastricon62", "krucifix", "kyles", "leonelmail", "lolamadeus",
            "magnuswaker", "micahlg", "michorvath", "minituffy", "mitchelk", "modusmogulus", "morganpurkis", "MrFossy",
            "MrPokephile", "nebulasnails", "nhill2003", "Pablobd", "Qat", "qubodup", "reg7783", "SlykMrByches",
            "tec_studio", "tonsil5", "Under7dude", "unfa", "User391915396", "V-ktor", "worthahep88", "Yoyodaman234",
        };

        struct Line
        {
            public Graphic text;   // linha de texto ou o logo
            public Color color;
            public float y;     // centro da linha, a partir do topo do conteúdo (positivo para baixo)
        }

        readonly List<Line> lines = new List<Line>();
        RectTransform canvasRect, content;
        CanvasGroup group, hintGroup;
        float cursor, finalY, time, groupAlpha, groupTarget, hintTimer, uncovered = 1f;

        public static CreditsRoll Create()
        {
            var go = new GameObject("[Credits]");
            var c = go.AddComponent<CreditsRoll>();
            c.Build();
            return c;
        }

        /// <summary>Começa a rolar (aparece num fade).</summary>
        public void Begin()
        {
            Running = true;
            groupTarget = 1f;
            StartMusic();   // se o epílogo ainda não começou a música
        }

        /// <summary>
        /// A música dos créditos (nossa, ArtSource/music/make_credits.py), do começo da faixa.
        /// O epílogo chama logo ao entrar na cena, antes do rolo aparecer; o volume vai subindo aos poucos.
        /// </summary>
        public void StartMusic()
        {
            if (music != null) return;
            var clip = Resources.Load<AudioClip>("Audio/music/music_credits");
            if (clip == null) return;
            music = gameObject.AddComponent<AudioSource>();
            music.clip = clip;
            music.playOnAwake = false;
            music.loop = false;
            music.spatialBlend = 0f;
            music.priority = 0;
            music.volume = 0f;
            music.time = 0f;
            music.Play();
            musicTime = 0f;
        }

        AudioSource music;
        float musicTime, musicFade = 1f;
        bool musicOut;
        Image blackout;

        public void FadeOut()
        {
            groupTarget = 0f;
            musicOut = true;   // a música some junto
        }

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasRect = (RectTransform)transform;
            group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            // a tela vai ficando preta com o rolo (o jogador não chega ao fim do vale)
            blackout = UIKit.Image(transform, "Blackout", new Color(0f, 0f, 0f, 0f), UIKit.Stretch("Blackout", transform));
            blackout.raycastTarget = false;

            // a mesma pincelada de tinta dos menus, do lado direito (a borda rasgada vira para o vale)
            var ink = UIKit.Rect("Ink", transform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(60f, 0f), new Vector2(1080f, 0f));
            var inkImg = UIKit.Raw(ink, "Img", UIKit.InkTexture(1080, 1080, UIKit.InkShape.Panel, 19, 0.7f), new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, 0.72f));
            inkImg.uvRect = new Rect(1f, 0f, -1f, 1f);

            var column = UIKit.Rect("Column", transform, new Vector2(0.74f, 0f), new Vector2(0.74f, 1f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(800f, 0f));
            content = UIKit.Rect("Content", column, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(800f, 10f));

            AddLogo(170f);
            Tag("ADAPT OR DIE", UIKit.Red, 50f);
            Gap(90f);
            Tag("ACT IV", UIKit.Grey, 36f);
            Name("UP IS DOWN", 68, 76f);
            Gap(150f);

            Heading("A GAME BY");
            Name("EDUARDO C", 56, 62f);
            Name("FILIPE R", 56, 62f);
            Name("VALERI K", 56, 62f);
            Gap(20f);
            Small("MADE IN UNITY 6 FOR A GAME JAM");
            Gap(150f);

            Heading("MUSIC");
            Entry("COMPOSED BY THE TEAM");
            Small("IN LMMS AND PYTHON, PLAYED BY FLUIDSYNTH");
            Small("PERCUSSION ONE-SHOTS FROM THE LMMS SAMPLE LIBRARY");
            Gap(50f);
            Heading("SAMPLED INSTRUMENTS");
            Entry("GENERALUSER GS SOUNDFONT");
            Small("BY S. CHRISTIAN COLLINS");
            Gap(150f);

            Heading("VIEWMODELS, GIBS & PALETTE");
            Entry("LIBREQUAKE PROJECT");
            Small("BSD-3-CLAUSE");
            Gap(150f);

            Heading("SOUND EFFECTS");
            Small("CC0 RECORDINGS FROM FREESOUND.ORG BY");
            Gap(22f);
            for (int i = 0; i < SoundAuthors.Length; i += 2)
            {
                string right = i + 1 < SoundAuthors.Length ? SoundAuthors[i + 1] : "";
                AddPair(SoundAuthors[i], right, 28, 40f);
            }
            Gap(22f);
            Small("EVERYTHING ELSE SYNTHESIZED BY THE TEAM");
            Gap(150f);

            Heading("INSPIRED BY");
            Entry("ULTRAKILL");
            Entry("QUAKE");
            Gap(260f);

            finalY = cursor + 40f;
            // o fecho: o cabeçalho carimbado dos menus (vermelho com o fio de luz), sem o desgaste
            var endRt = UIKit.Rect("Line", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -(cursor + 50f)), new Vector2(900f, 100f));
            var end = UIKit.Header(endRt, "THANK YOU FOR PLAYING", 92, TextAnchor.MiddleCenter, false);
            lines.Add(new Line { text = end, color = Color.white, y = cursor + 50f });
            cursor += 100f;

            // depois do rolo: como sair (a mesma barra de teclas dos menus)
            var hintRt = UIKit.BottomRight(transform, "EndHint", 72f, 52f, 900f, 44f);
            PromptBar.Create(hintRt, false, 22, new PromptBar.Entry("ESC", "MENU", "RETURN TO THE TITLE"));
            hintGroup = hintRt.gameObject.AddComponent<CanvasGroup>();
            hintGroup.alpha = 0f;
        }

        /// <summary>Título de seção: caixa alta espaçada em vermelho, com um fio curto embaixo.</summary>
        void Heading(string text)
        {
            float y = cursor + 20f;
            var rt = LineRect(y, 40f);
            lines.Add(new Line { text = UIKit.Caption(rt, text, 22, TextAnchor.MiddleCenter, UIKit.Red, true), color = UIKit.Red, y = y });
            var rule = UIKit.Rect("Rule", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -(y + 22f)), new Vector2(46f, 3f));
            var img = rule.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            lines.Add(new Line { text = img, color = UIKit.Red, y = y + 22f });
            cursor += 52f;
        }

        /// <summary>Linha curta espaçada (lema, número do ato).</summary>
        void Tag(string text, Color color, float height)
        {
            float y = cursor + height * 0.5f;
            lines.Add(new Line { text = UIKit.Caption(LineRect(y, height), text, 24, TextAnchor.MiddleCenter, color, true), color = color, y = y });
            cursor += height;
        }

        /// <summary>Nome grande (Bebas, branco).</summary>
        void Name(string text, int size, float height)
        {
            float y = cursor + height * 0.5f;
            lines.Add(new Line { text = UIKit.Label(LineRect(y, height), text, size, TextAnchor.MiddleCenter, UIKit.White, Face.Display, size * 0.04f), color = UIKit.White, y = y });
            cursor += height;
        }

        /// <summary>Crédito de uma linha (condensado, branco).</summary>
        void Entry(string text)
        {
            float y = cursor + 23f;
            lines.Add(new Line { text = UIKit.Label(LineRect(y, 46f), text, 34, TextAnchor.MiddleCenter, UIKit.White, Face.Condensed, 1f), color = UIKit.White, y = y });
            cursor += 46f;
        }

        RectTransform LineRect(float y, float height)
            => UIKit.Rect("Line", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -y), new Vector2(800f, height));

        /// <summary>O logo oficial (Resources/UI/WrathLogo.png) no topo dos créditos; sem o arquivo, o nome em texto.</summary>
        void AddLogo(float height)
        {
            var tex = Resources.Load<Texture2D>("UI/WrathLogo");
            if (tex == null) { Name("WRATH", 120, 130f); return; }
            const float w = 720f;
            var rt = UIKit.Rect("Logo", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -(cursor + height * 0.5f)), new Vector2(w, w * 322f / 1600f));
            var img = rt.gameObject.AddComponent<RawImage>();
            img.texture = tex;
            img.raycastTarget = false;
            lines.Add(new Line { text = img, color = Color.white, y = cursor + height * 0.5f });
            cursor += height;
        }

        /// <summary>Linha miúda (Barlow, cinza).</summary>
        void Small(string text)
        {
            float y = cursor + 17f;
            lines.Add(new Line { text = UIKit.Label(LineRect(y, 34f), text, 21, TextAnchor.MiddleCenter, UIKit.Grey, Face.Body, 0.5f), color = UIKit.Grey, y = y });
            cursor += 34f;
        }

        void Gap(float h) => cursor += h;

        /// <summary>Dois nomes lado a lado, encostados no meio da coluna (com um ponto vermelho entre eles).</summary>
        void AddPair(string left, string right, int size, float height)
        {
            float y = cursor + height * 0.5f;
            var l = UIKit.Rect("Name", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(1f, 0.5f), new Vector2(-18f, -y), new Vector2(380f, height));
            var r = UIKit.Rect("Name", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0.5f), new Vector2(18f, -y), new Vector2(380f, height));
            var lt = UIKit.Label(l, left.ToUpperInvariant(), size, TextAnchor.MiddleRight, UIKit.White, Face.Condensed, 0.5f);
            var rtx = UIKit.Label(r, right.ToUpperInvariant(), size, TextAnchor.MiddleLeft, UIKit.White, Face.Condensed, 0.5f);
            lines.Add(new Line { text = lt, color = UIKit.White, y = y });
            lines.Add(new Line { text = rtx, color = UIKit.White, y = y });
            if (!string.IsNullOrEmpty(right))
            {
                var dot = UIKit.Rect("Dot", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -y), new Vector2(6f, 6f));
                var d = dot.gameObject.AddComponent<Image>();
                d.raycastTarget = false;
                lines.Add(new Line { text = d, color = UIKit.Red, y = y });
            }
            cursor += height;
        }

        void Update()
        {
            float dt = TimeController.Paused ? 0f : Time.unscaledDeltaTime;
            groupAlpha = Mathf.MoveTowards(groupAlpha, groupTarget, dt / 2.5f);
            // por baixo do menu de pausa o rolo some (a barra de teclas dele ocupa o mesmo canto)
            uncovered = Mathf.MoveTowards(uncovered, WrathMenu.Covering ? 0f : 1f, Time.unscaledDeltaTime * 10f);
            group.alpha = groupAlpha * uncovered;
            if (music != null)
            {
                // entra em 1,5 s e vai subindo devagar: 40% no começo, cheia lá pelos 45 s; some ao sair
                musicTime += dt;
                musicFade = Mathf.MoveTowards(musicFade, musicOut ? 0f : 1f, Time.unscaledDeltaTime / 2.5f);
                float rise = Mathf.Clamp01(musicTime / 1.5f) * Mathf.Lerp(0.4f, 1f, Smooth(0f, 45f, musicTime));
                music.volume = Mathf.Clamp01(GameSettings.Current.musicVolume) * rise * musicFade;
            }
            float dark = Smooth(0.03f, 0.35f, Progress);
            if (blackout != null) blackout.color = new Color(0f, 0f, 0f, dark);
            if (dark >= 0.99f && !TimeController.Paused) WrathInput.GameplayEnabled = false;   // no preto, o jogador para
            if (!Running) return;

            float screenH = canvasRect.rect.height;
            time = Mathf.Min(duration, time + dt);
            // a última linha para exatamente no meio da tela
            float endPos = finalY + 40f + screenH * 0.5f;
            float pos = Mathf.Lerp(0f, endPos, Progress);
            content.anchoredPosition = new Vector2(0f, pos);

            foreach (var l in lines)
            {
                float screenY = pos - l.y;   // altura do centro da linha a partir da base da tela
                float a = Smooth(0f, screenH * 0.12f, screenY) * (1f - Smooth(screenH * 0.8f, screenH * 0.95f, screenY));
                var c = l.color;
                c.a *= a;
                l.text.color = c;
            }

            if (!Finished && Progress >= 1f)
            {
                Finished = true;
                hintTimer = 0f;
                Completed?.Invoke();
            }
            if (Finished)
            {
                hintTimer += dt;
                hintGroup.alpha = Mathf.Clamp01((hintTimer - 3f) / 1.5f) * (0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 2.2f));
            }
        }

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }
    }
}
