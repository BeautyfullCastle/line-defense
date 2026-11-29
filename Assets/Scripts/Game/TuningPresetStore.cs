using System;
using System.Collections.Generic;
using UnityEngine;

namespace LineDefense.View
{
    /// <summary>레벨툴에서 이름을 붙여 저장한 안 하나입니다. 바꾼 상수와 그 값만 가집니다.</summary>
    [Serializable]
    public sealed class TuningPreset
    {
        public string Name;
        public string Memo;
        public string SavedAt;
        public List<TuningPresetValue> Values = new List<TuningPresetValue>();
    }

    [Serializable]
    public sealed class TuningPresetValue
    {
        public string Key;
        public float Value;
    }

    /// <summary>저장한 안을 이 PC의 PlayerPrefs에 둡니다. 다른 PC로는 옮겨지지 않으므로 공유는 xlsx 내보내기를 씁니다.</summary>
    public static class TuningPresetStore
    {
        private const string PrefKey = "leveltool.presets";

        [Serializable]
        private sealed class Library
        {
            public List<TuningPreset> Items = new List<TuningPreset>();
        }

        /// <summary>저장한 안을 최근에 저장한 순서로 돌려줍니다.</summary>
        public static List<TuningPreset> All()
        {
            string json = PlayerPrefs.GetString(PrefKey, string.Empty);
            if (json.Length == 0)
            {
                return new List<TuningPreset>();
            }

            try
            {
                return JsonUtility.FromJson<Library>(json)?.Items ?? new List<TuningPreset>();
            }
            catch (ArgumentException e)
            {
                Debug.LogWarning("저장한 레벨툴 안을 읽지 못했습니다: " + e.Message);
                return new List<TuningPreset>();
            }
        }

        /// <summary>같은 이름이 있으면 덮어씁니다.</summary>
        public static void Save(TuningPreset preset)
        {
            var items = All();
            items.RemoveAll(item => item.Name == preset.Name);
            items.Insert(0, preset);
            Write(items);
        }

        public static void Delete(string name)
        {
            var items = All();
            items.RemoveAll(item => item.Name == name);
            Write(items);
        }

        private static void Write(List<TuningPreset> items)
        {
            PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(new Library { Items = items }));
            PlayerPrefs.Save();
        }
    }
}
