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
    /// Coluna do lado direito (o sol fica à esquerda da trilha), letras com contorno escuro para ler contra o céu,
    /// e cada linha some suave nas bordas de cima e de baixo. Termina parado em "THANK YOU FOR PLAYING".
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

        static readonly Color Gold = new Color(1f, 0.82f, 0.52f);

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
        float cursor, finalY, time, groupAlpha, groupTarget, hintTimer;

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
        /// A música dos créditos ("eu metaforicamente não sei nadar", de Mariposa Alice), do começo da faixa.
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

            var column = UIKit.Rect("Column", transform, new Vector2(0.74f, 0f), new Vector2(0.74f, 1f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(800f, 0f));
            content = UIKit.Rect("Content", column, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(800f, 10f));

            AddLogo(170f);
            Add("ADAPT OR DIE", 30, Gold, 50f);
            Gap(90f);
            Add("ACT IV", 26, UIKit.Ash, 40f);
            Add("UP IS DOWN", 46, UIKit.Bone, 60f);
            Gap(150f);

            Heading("A GAME BY");
            Add("EDUARDO C", 40, UIKit.Bone, 54f);
            Add("FILIPE R", 40, UIKit.Bone, 54f);
            Add("VALERI K", 40, UIKit.Bone, 54f);
            Gap(24f);
            Small("MADE IN UNITY 6 FOR A GAME JAM");
            Gap(150f);

            Heading("ACT II BATTLE MUSIC");
            Add("S'LICONE", 40, UIKit.Bone, 54f);
            Small("BY YUNG EXU");
            Gap(40f);
            Heading("CREDITS MUSIC");
            Add("EU METAFORICAMENTE NÃO SEI NADAR", 32, UIKit.Bone, 46f);
            Small("BY MARIPOSA ALICE");
            Gap(40f);
            Heading("OTHER MUSIC");
            Add("COMPOSED BY THE TEAM IN LMMS", 32, UIKit.Bone, 46f);
            Small("PERCUSSION ONE-SHOTS FROM THE LMMS SAMPLE LIBRARY");
            Gap(40f);
            Heading("PHASE 2 INSTRUMENTS");
            Add("GENERALUSER GS SOUNDFONT", 32, UIKit.Bone, 46f);
            Small("BY S. CHRISTIAN COLLINS");
            Gap(150f);

            Heading("VIEWMODELS, GIBS & PALETTE");
            Add("LIBREQUAKE PROJECT", 32, UIKit.Bone, 46f);
            Small("BSD-3-CLAUSE");
            Gap(150f);

            Heading("SOUND EFFECTS");
            Small("CC0 RECORDINGS FROM FREESOUND.ORG BY");
            Gap(26f);
            for (int i = 0; i < SoundAuthors.Length; i += 2)
            {
                string right = i + 1 < SoundAuthors.Length ? SoundAuthors[i + 1] : "";
                AddPair(SoundAuthors[i], right, 28, 42f);
            }
            Gap(26f);
            Small("EVERYTHING ELSE SYNTHESIZED BY THE TEAM");
            Gap(150f);

            Heading("INSPIRED BY");
            Add("ULTRAKILL", 32, UIKit.Bone, 46f);
            Add("QUAKE", 32, UIKit.Bone, 46f);
            Gap(260f);

            finalY = cursor + 40f;
            Add("THANK YOU FOR PLAYING", 56, UIKit.Bone, 80f, true);

            // depois do rolo: como sair
            var hintRt = UIKit.Rect("EndHint", transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(900f, 40f));
            UIKit.Text(hintRt, "ESC  —  RETURN TO THE TITLE", 22, TextAnchor.MiddleCenter, UIKit.Ash, false);
            hintGroup = hintRt.gameObject.AddComponent<CanvasGroup>();
            hintGroup.alpha = 0f;
        }

        void Heading(string text) => Add(text, 24, Gold, 40f);

        /// <summary>O logo oficial (Resources/UI/WrathLogo.png) no topo dos créditos; sem o arquivo, o nome em texto.</summary>
        void AddLogo(float height)
        {
            var tex = Resources.Load<Texture2D>("UI/WrathLogo");
            if (tex == null) { Add("WRATH", 104, UIKit.Bone, 120f, true); return; }
            const float w = 720f;
            var rt = UIKit.Rect("Logo", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -(cursor + height * 0.5f)), new Vector2(w, w * 322f / 1600f));
            var img = rt.gameObject.AddComponent<RawImage>();
            img.texture = tex;
            img.raycastTarget = false;
            lines.Add(new Line { text = img, color = Color.white, y = cursor + height * 0.5f });
            cursor += height;
        }
        void Small(string text) => Add(text, 22, UIKit.Ash, 34f);
        void Gap(float h) => cursor += h;

        void Add(string text, int size, Color color, float height, bool glow = false)
        {
            var rt = UIKit.Rect("Line", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -(cursor + height * 0.5f)), new Vector2(800f, height));
            var t = UIKit.Text(rt, text, size, TextAnchor.MiddleCenter, color, glow);
            lines.Add(new Line { text = t, color = color, y = cursor + height * 0.5f });
            cursor += height;
        }

        /// <summary>Dois nomes lado a lado, encostados no meio da coluna.</summary>
        void AddPair(string left, string right, int size, float height)
        {
            float y = cursor + height * 0.5f;
            var l = UIKit.Rect("Name", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(1f, 0.5f), new Vector2(-18f, -y), new Vector2(380f, height));
            var r = UIKit.Rect("Name", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0.5f), new Vector2(18f, -y), new Vector2(380f, height));
            var lt = UIKit.Text(l, left, size, TextAnchor.MiddleRight, UIKit.Bone, false);
            var rtx = UIKit.Text(r, right, size, TextAnchor.MiddleLeft, UIKit.Bone, false);
            lt.fontStyle = FontStyle.Normal;
            rtx.fontStyle = FontStyle.Normal;
            lines.Add(new Line { text = lt, color = UIKit.Bone, y = y });
            lines.Add(new Line { text = rtx, color = UIKit.Bone, y = y });
            cursor += height;
        }

        void Update()
        {
            float dt = TimeController.Paused ? 0f : Time.unscaledDeltaTime;
            groupAlpha = Mathf.MoveTowards(groupAlpha, groupTarget, dt / 2.5f);
            group.alpha = groupAlpha;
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
