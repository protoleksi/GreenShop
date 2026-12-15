using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GreenShop
{
    /// <summary>
    /// Финал демо-версии (Этап 7):
    /// - Кнопка «Завершить сезон» в HUD (активируется при Coins >= GameConfig.WinCoinsThreshold)
    /// - Модалка поздравления со статистикой (монеты, продано цветов) и кнопками «Играть дальше» / «Начать заново»
    /// </summary>
    public class SeasonEndUI : MonoBehaviour
    {
        public static SeasonEndUI Instance { get; private set; }

        [Header("Конфигурация")]
        [SerializeField] private GameConfig gameConfig;
        [SerializeField] private int fallbackWinCoins = 3000;

        [Header("HUD Кнопка")]
        [SerializeField] private Button finishSeasonButton;
        [SerializeField] private Image finishSeasonBg;
        [SerializeField] private TMP_Text finishSeasonLabel;
        [SerializeField] private Color lockedButtonColor = new Color(0.32f, 0.25f, 0.19f, 0.72f);
        [SerializeField] private Color readyButtonColor = new Color(0.24f, 0.56f, 0.26f, 0.98f);

        [Header("Модальное окно победы")]
        [SerializeField] private GameObject modalRoot;
        [SerializeField] private TMP_Text statsCoinsText;
        [SerializeField] private TMP_Text statsSoldText;
        [SerializeField] private Button continueButton;
        [SerializeField] private Button restartButton;

        public bool IsModalOpen => modalRoot != null && modalRoot.activeSelf;
        public bool IsFinishAvailable => finishSeasonButton != null && finishSeasonButton.interactable;

        public int WinThreshold => gameConfig != null ? gameConfig.WinCoinsThreshold : fallbackWinCoins;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            if (finishSeasonButton != null)
            {
                finishSeasonButton.onClick.AddListener(OpenModal);
            }
            if (continueButton != null)
            {
                continueButton.onClick.AddListener(CloseModal);
            }
            if (restartButton != null)
            {
                restartButton.onClick.AddListener(HandleRestartClicked);
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.CoinsChanged += OnCoinsChanged;
            }

            if (modalRoot != null)
            {
                modalRoot.SetActive(false);
            }

            RefreshFinishButton();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;

            if (finishSeasonButton != null) finishSeasonButton.onClick.RemoveListener(OpenModal);
            if (continueButton != null) continueButton.onClick.RemoveListener(CloseModal);
            if (restartButton != null) restartButton.onClick.RemoveListener(HandleRestartClicked);

            if (GameManager.Instance != null)
            {
                GameManager.Instance.CoinsChanged -= OnCoinsChanged;
            }
        }

        private void OnCoinsChanged(double _)
        {
            RefreshFinishButton();
        }

        public void RefreshFinishButton()
        {
            double coins = GameManager.Instance != null ? GameManager.Instance.Coins : 0.0;
            int threshold = WinThreshold;
            bool unlocked = coins >= threshold;

            if (finishSeasonButton != null)
            {
                finishSeasonButton.interactable = unlocked;
            }
            if (finishSeasonBg != null)
            {
                finishSeasonBg.color = unlocked ? readyButtonColor : lockedButtonColor;
            }
            if (finishSeasonLabel != null)
            {
                finishSeasonLabel.text = unlocked ? "Завершить сезон!" : $"Сезон ({NumberFormat.Compact(coins)}/{threshold})";
                finishSeasonLabel.color = unlocked ? Color.white : new Color(0.88f, 0.84f, 0.78f, 0.85f);
            }
        }

        public void OpenModal()
        {
            if (modalRoot == null) return;
            AudioManager.Instance?.PlayButtonClick();

            double coins = GameManager.Instance != null ? GameManager.Instance.Coins : 0.0;
            int sold = GameManager.Instance != null ? GameManager.Instance.TotalSoldFlowers : 0;

            if (statsCoinsText != null)
            {
                statsCoinsText.text = $"Накоплено монет: {NumberFormat.Compact(coins)}";
            }
            if (statsSoldText != null)
            {
                statsSoldText.text = $"Продано цветов: {sold}";
            }

            modalRoot.SetActive(true);
        }

        public void CloseModal()
        {
            AudioManager.Instance?.PlayButtonClick();
            if (modalRoot != null)
            {
                modalRoot.SetActive(false);
            }
        }

        private void HandleRestartClicked()
        {
            AudioManager.Instance?.PlayButtonClick();
            if (modalRoot != null) modalRoot.SetActive(false);
            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.RestartNewGame();
            }
            else
            {
                SaveSystem.DeleteSave();
                GameManager.Instance?.ResetProgress();
                UnityEngine.SceneManagement.SceneManager.LoadScene(
                    UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            }
        }

        public void SetupReferences(GameConfig cfg, Button finishBtn, Image finishBg, TMP_Text finishTxt,
            GameObject modal, TMP_Text coinsTxt, TMP_Text soldTxt, Button contBtn, Button restBtn)
        {
            gameConfig = cfg;
            finishSeasonButton = finishBtn;
            finishSeasonBg = finishBg;
            finishSeasonLabel = finishTxt;
            modalRoot = modal;
            statsCoinsText = coinsTxt;
            statsSoldText = soldTxt;
            continueButton = contBtn;
            restartButton = restBtn;
        }
    }
}
