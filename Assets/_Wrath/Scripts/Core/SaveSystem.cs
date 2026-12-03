using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Wrath.Core
{
    /// <summary>Progresso de um slot de save.</summary>
    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public string created;
        public string lastPlayed;
        public int runs;
        public int deaths;
        public int clears;                  // vezes que o anjo do 1º círculo morreu
        public float playTime;              // segundos jogados
        public float bestTime = -1f;        // segundos da melhor vitória
        public int bestScore;
        public int bestRank = -1;           // índice em StyleMeter.ranks
        public int bestDifficulty = -1;     // maior dificuldade vencida
        public List<int> relics = new List<int>();   // círculos (0-8) cujas relíquias já foram pegas

        public int CirclesCleared => relics.Count;
        public bool IsNew => runs == 0;
    }

    /// <summary>
    /// 3 slots de save em &lt;persistentDataPath&gt;/saves/slot_N.json. O slot ativo fica no PlayerPrefs.
    /// O GameDirector atualiza o slot ativo (início de partida, mortes, vitória, relíquias, tempo jogado).
    /// </summary>
    public static class SaveSystem
    {
        public const int SlotCount = 3;
        const string ActiveKey = "wrath.activeSlot";

        static SaveData active;
        static int activeIndex = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { active = null; activeIndex = -1; }

        static string Folder => Path.Combine(Application.persistentDataPath, "saves");
        static string FileOf(int slot) => Path.Combine(Folder, "slot_" + (slot + 1) + ".json");

        public static int ActiveSlot
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(ActiveKey, 0), 0, SlotCount - 1);
            set
            {
                PlayerPrefs.SetInt(ActiveKey, Mathf.Clamp(value, 0, SlotCount - 1));
                PlayerPrefs.Save();
                active = null;
            }
        }

        public static bool Exists(int slot) => File.Exists(FileOf(slot));

        public static SaveData Load(int slot)
        {
            try
            {
                if (Exists(slot))
                {
                    var d = JsonUtility.FromJson<SaveData>(File.ReadAllText(FileOf(slot)));
                    if (d != null)
                    {
                        if (d.relics == null) d.relics = new List<int>();
                        return d;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[WRATH] save " + (slot + 1) + " inválido: " + e.Message);
            }
            return null;
        }

        /// <summary>O save do slot ativo (criado na hora se ainda não existir).</summary>
        public static SaveData Active
        {
            get
            {
                int slot = ActiveSlot;
                if (active != null && activeIndex == slot) return active;
                active = Load(slot) ?? new SaveData { created = Now() };
                activeIndex = slot;
                return active;
            }
        }

        public static void SaveActive()
        {
            var d = Active;
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(FileOf(activeIndex), JsonUtility.ToJson(d, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[WRATH] não deu para gravar o save: " + e.Message);
            }
        }

        public static void Delete(int slot)
        {
            try
            {
                if (Exists(slot)) File.Delete(FileOf(slot));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[WRATH] não deu para apagar o save: " + e.Message);
            }
            if (slot == activeIndex) active = null;
        }

        public static string Now() => DateTime.Now.ToString("yyyy-MM-dd HH:mm");

        public static string FormatTime(float seconds)
        {
            if (seconds < 0f) return "--:--";
            int m = Mathf.FloorToInt(seconds / 60f), s = Mathf.FloorToInt(seconds % 60f);
            return m.ToString("00") + ":" + s.ToString("00");
        }

        public static string FormatPlayTime(float seconds)
        {
            int h = Mathf.FloorToInt(seconds / 3600f), m = Mathf.FloorToInt(seconds % 3600f / 60f);
            return h + "h " + m.ToString("00") + "m";
        }
    }
}
