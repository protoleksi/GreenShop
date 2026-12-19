using System;
using UnityEngine;

namespace GreenShop
{
    /// <summary>
    /// Система сохранений GreenShop (WebGL-совместимая).
    /// Хранилище: исключительно PlayerPrefs (одна JSON-строка под ключом greenshop_save).
    /// </summary>
    public static class SaveSystem
    {
        public const string PlayerPrefsKey = "greenshop_save";

        /// <summary>Есть ли сохранённая строка в PlayerPrefs.</summary>
        public static bool HasSave
        {
            get
            {
                try
                {
                    return PlayerPrefs.HasKey(PlayerPrefsKey) &&
                           !string.IsNullOrWhiteSpace(PlayerPrefs.GetString(PlayerPrefsKey, string.Empty));
                }
                catch (Exception exception)
                {
                    Debug.LogWarning($"[SaveSystem] Хранилище PlayerPrefs недоступно: {exception.Message}");
                    return false;
                }
            }
        }

        /// <summary>Записать данные в PlayerPrefs в формате JSON.</summary>
        public static void Save(SaveData data)
        {
            if (data == null)
            {
                Debug.LogWarning("[SaveSystem] Попытка сохранить null.");
                return;
            }

            data.version = SaveData.CurrentVersion;

            try
            {
                string json = JsonUtility.ToJson(data, false);
                PlayerPrefs.SetString(PlayerPrefsKey, json);
                PlayerPrefs.Save();
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[SaveSystem] Не удалось сохранить игру в PlayerPrefs: {exception.Message}");
            }
        }

        /// <summary>Загрузить сохранение из PlayerPrefs. При ошибке или отсутствии возвращает чистое состояние.</summary>
        public static SaveData Load()
        {
            if (!PlayerPrefs.HasKey(PlayerPrefsKey))
            {
                return new SaveData();
            }

            try
            {
                string json = PlayerPrefs.GetString(PlayerPrefsKey, string.Empty);
                SaveData data = ReadJsonString(json);
                if (data == null)
                {
                    Debug.LogWarning("[SaveSystem] Повреждённое или пустое сохранение — запуск с чистого состояния.");
                    return new SaveData();
                }

                return Migrate(data);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[SaveSystem] Ошибка загрузки сохранения ({exception.Message}) — запуск с чистого состояния.");
                return new SaveData();
            }
        }

        /// <summary>Удалить сохранение из PlayerPrefs.</summary>
        public static void DeleteSave()
        {
            try
            {
                PlayerPrefs.DeleteKey(PlayerPrefsKey);
                PlayerPrefs.Save();
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[SaveSystem] Не удалось удалить сохранение: {exception.Message}");
            }
        }

        private static SaveData ReadJsonString(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            try
            {
                SaveData parsed = JsonUtility.FromJson<SaveData>(json);
                if (parsed == null || parsed.version <= 0 || parsed.version > SaveData.CurrentVersion)
                {
                    Debug.LogWarning($"[SaveSystem] Неизвестная версия сохранения: {(parsed != null ? parsed.version.ToString() : "null")}");
                    return null;
                }
                return parsed;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[SaveSystem] Некорректный JSON сохранения: {exception.Message}");
                return null;
            }
        }

        /// <summary>Привести старые сохранения к актуальной версии.</summary>
        private static SaveData Migrate(SaveData data)
        {
            if (data.upgrades == null) data.upgrades = new System.Collections.Generic.List<UpgradeSaveData>();
            if (data.cells == null) data.cells = new System.Collections.Generic.List<GridCellSaveData>();
            if (data.shopInventory == null) data.shopInventory = new System.Collections.Generic.List<ShopFlowerItem>();
            if (data.plants == null) data.plants = new System.Collections.Generic.List<PlantSaveData>();
            if (data.unlockedZones == null) data.unlockedZones = new System.Collections.Generic.List<string>();

            if (double.IsNaN(data.coins) || double.IsInfinity(data.coins) || data.coins < 0.0)
            {
                data.coins = 15.0;
            }
            if (data.totalSoldFlowers < 0)
            {
                data.totalSoldFlowers = 0;
            }

            foreach (var cell in data.cells)
            {
                if (cell == null) continue;
                if (float.IsNaN(cell.lockedSellPriceBonus) || float.IsInfinity(cell.lockedSellPriceBonus) || cell.lockedSellPriceBonus < 0f)
                {
                    cell.lockedSellPriceBonus = 0f;
                }
            }

            if (data.version < SaveData.CurrentVersion)
            {
                data.version = SaveData.CurrentVersion;
            }

            return data;
        }
    }
}
