using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Wrath.Core
{
    /// <summary>
    /// Gravações que substituem os sons sintetizados em código (ChaseSynth do Ato 3, AbyssSynth do Ato 4 e do epílogo).
    /// Get("act3/rumble") procura Resources/Audio/act3/rumble_01, _02... e sorteia uma variação sem repetir a última;
    /// sem arquivo devolve null e quem chamou usa o som sintetizado (nada quebra se a pasta não existir).
    /// Os arquivos vêm de ArtSource/sfx/import_recorded.py, já com o volume do som sintetizado que substituem.
    /// </summary>
    public static class RecordedClips
    {
        static readonly Regex Variation = new Regex(@"_\d+$");
        static readonly Dictionary<string, AudioClip[]> Groups = new Dictionary<string, AudioClip[]>();
        static readonly HashSet<string> LoadedFolders = new HashSet<string>();
        static readonly Dictionary<string, int> LastPick = new Dictionary<string, int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Groups.Clear();
            LoadedFolders.Clear();
            LastPick.Clear();
        }

        public static AudioClip Get(string key)
        {
            int slash = key.LastIndexOf('/');
            if (slash <= 0) return null;
            string folder = key.Substring(0, slash);
            if (LoadedFolders.Add(folder))
            {
                var temp = new Dictionary<string, List<AudioClip>>();
                foreach (var c in Resources.LoadAll<AudioClip>(Sfx.Folder + folder))
                {
                    string group = folder + "/" + Variation.Replace(c.name, "");
                    if (!temp.TryGetValue(group, out var list)) temp[group] = list = new List<AudioClip>();
                    list.Add(c);
                }
                foreach (var kv in temp)
                {
                    kv.Value.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                    Groups[kv.Key] = kv.Value.ToArray();
                }
            }
            if (!Groups.TryGetValue(key, out var clips) || clips.Length == 0) return null;
            if (clips.Length == 1) return clips[0];
            int i;
            if (LastPick.TryGetValue(key, out int last)) { i = Random.Range(0, clips.Length - 1); if (i >= last) i++; }
            else i = Random.Range(0, clips.Length);
            LastPick[key] = i;
            return clips[i];
        }
    }
}
