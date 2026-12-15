using UnityEngine;

namespace GreenShop
{
    /// <summary>
    /// Общие параметры игры и условие финала демо-версии.
    /// </summary>
    [CreateAssetMenu(fileName = "GameConfig", menuName = "GreenShop/Конфиг игры (GameConfig)")]
    public class GameConfig : ScriptableObject
    {
        [Header("Старт и сохранение")]
        [SerializeField, Min(0)] private int startingCoins = 15;
        [SerializeField, Min(0.2f)] private float autoSaveThrottleSeconds = 1f;

        [Header("Финал демо-версии")]
        [Tooltip("Порог монет, при достижении которого открывается кнопка «Завершить сезон».")]
        [SerializeField, Min(1)] private int winCoinsThreshold = 3000;

        public int StartingCoins => startingCoins;
        public float AutoSaveThrottleSeconds => autoSaveThrottleSeconds;
        public int WinCoinsThreshold => winCoinsThreshold;
    }
}
