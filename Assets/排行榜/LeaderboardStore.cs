using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace UbiquitousChainsaw
{
    /// <summary>排行榜 JSON 文件结构：每个账号只保留一条最高分记录。</summary>
    [Serializable]
    public class LeaderboardFile
    {
        public List<LeaderboardEntry> entries = new List<LeaderboardEntry>();
    }

    /// <summary>排行榜本地存储：按账号保存最高分，读取时按分数从高到低排序。</summary>
    public static class LeaderboardStore
    {
        private static string FilePath
        {
            get { return Path.Combine(Application.persistentDataPath, "leaderboard.json"); }
        }

        /// <summary>读取全部账号记录，按最高分降序排列。</summary>
        public static List<LeaderboardEntry> GetSorted()
        {
            LeaderboardFile data = Load();
            data.entries.Sort((a, b) => b.score.CompareTo(a.score));
            return data.entries;
        }

        /// <summary>提交成绩；只有高于该账号原记录时才写入。</summary>
        public static void Submit(string user, int score, int floorsCleared = 0)
        {
            if (string.IsNullOrEmpty(user)) return;

            LeaderboardFile data = Load();
            LeaderboardEntry record = data.entries.Find(e => e.playerName == user);
            if (record == null)
            {
                data.entries.Add(new LeaderboardEntry(user, score, floorsCleared));
            }
            else
            {
                bool scoreImproved = score > record.score;
                bool floorsImproved = floorsCleared > record.floorsCleared;
                if (!scoreImproved && !floorsImproved) return;
                if (scoreImproved) record.score = score;
                if (floorsImproved) record.floorsCleared = floorsCleared;
            }

            Save(data);
        }

        /// <summary>取某个账号的最高分，没有记录时返回 0。</summary>
        public static int GetBest(string user)
        {
            if (string.IsNullOrEmpty(user)) return 0;
            LeaderboardFile data = Load();
            LeaderboardEntry record = data.entries.Find(e => e.playerName == user);
            return record != null ? record.score : 0;
        }

        /// <summary>取某个账号的最高通关层数，没有记录时返回 0。</summary>
        public static int GetBestFloors(string user)
        {
            if (string.IsNullOrEmpty(user)) return 0;
            LeaderboardFile data = Load();
            LeaderboardEntry record = data.entries.Find(e => e.playerName == user);
            return record != null ? record.floorsCleared : 0;
        }

        private static LeaderboardFile Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    LeaderboardFile data = JsonUtility.FromJson<LeaderboardFile>(
                        File.ReadAllText(FilePath, Encoding.UTF8));
                    if (data != null && data.entries != null) return data;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Leaderboard] 读取排行榜失败：" + e.Message);
            }
            return new LeaderboardFile();
        }

        private static void Save(LeaderboardFile data)
        {
            try
            {
                File.WriteAllText(FilePath, JsonUtility.ToJson(data, true), new UTF8Encoding(false));
            }
            catch (Exception e)
            {
                Debug.LogError("[Leaderboard] 保存排行榜失败：" + e.Message);
            }
        }
    }
}
