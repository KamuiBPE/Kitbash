// SaveSystem.cs
// 作用：把一局的进度（种子/层数/金币/武器四部位/两个背包/技力/回血/血量/位置）序列化到 Save/save.json。
// 技巧：Newtonsoft.Json + 纯 DTO，不序列化 Unity 对象；读档重建 WeaponRuntime 与 InventoryModel。
using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace Kitbash.Save
{
    [Serializable]
    public class PartSave
    {
        public int weapon;
        public int slot;
        public int stat;
        public int sockets;
        public int[] gems = new[] { -1, -1, -1, -1 };
        public bool isArtifact;
        public int artifactRightWeapon;
    }

    [Serializable]
    public class RunSave
    {
        public int version = 1;
        public int seed;
        public int layer = 1;
        public int gold;
        public bool merchantSeen;
        public bool chestSeen;
        public int merchantCount;
        public int chestCount;
        public bool forgeGenerated;
        public PartSave[] weapon = new PartSave[4];
        public List<PartSave> partsBag = new List<PartSave>();
        public int[] partsBagIndex = new int[0];
        public List<int> gemsBag = new List<int>();
        public int[] gemsBagIndex = new int[0];
        public int tech;
        public int healCharges;
        public int healEnergy;
        public int hp;
        public int maxHp;
        public float px;
        public float py;
        public bool inLobby;
        public string savedAt;
    }

    /// <summary>存档读写。</summary>
    public static class SaveSystem
    {
        private static string Folder
        {
            get
            {
                // 编辑器写到工程根目录 Save；构建后写到 exe 同级 Save
                string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                return Path.Combine(root, "Save");
            }
        }

        public static string FilePath => Path.Combine(Folder, "save.json");

        public static bool Exists()
        {
            return File.Exists(FilePath);
        }

        public static void Save(RunSave data)
        {
            Directory.CreateDirectory(Folder);
            data.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            string json = JsonConvert.SerializeObject(data, Formatting.Indented);
            File.WriteAllText(FilePath, json);
            Debug.Log("[Save] 已保存到 " + FilePath);
        }

        public static RunSave Load()
        {
            if (!Exists()) return null;
            try
            {
                string json = File.ReadAllText(FilePath);
                return JsonConvert.DeserializeObject<RunSave>(json);
            }
            catch (Exception e)
            {
                Debug.LogError("[Save] 读取失败: " + e.Message);
                return null;
            }
        }

        public static void Delete()
        {
            if (Exists()) File.Delete(FilePath);
        }
    }
}
